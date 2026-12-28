using System;
using System.IO;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using GroCartAPI.Database;
using GroCartAPI.Helper;
using GroCartAPI.IService;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GroCartAPI.Controllers
{
    public class DualPhotoBase64RequestDto
    {
        public string Barcode { get; set; } = string.Empty;
        public string FrontBase64 { get; set; } = string.Empty;
        public string? BackBase64 { get; set; }
    }

    [ApiController]
    [Route("api/v2/product-identity")]
    [Authorize(Roles = "Seller,Admin")]
    public class ProductIdentificationController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IBarcodeValidationService _barcodeValidator;
        private readonly IDualPhotoPackagingService _packagingService;
        private readonly IProductStudioImageService _studioImageService;
        private readonly IBlobStorageService _blobStorageService;
        private readonly ILogger<ProductIdentificationController> _logger;

        public ProductIdentificationController(
            ApplicationDbContext db,
            IBarcodeValidationService barcodeValidator,
            IDualPhotoPackagingService packagingService,
            IProductStudioImageService studioImageService,
            IBlobStorageService blobStorageService,
            ILogger<ProductIdentificationController> logger)
        {
            _db = db;
            _barcodeValidator = barcodeValidator;
            _packagingService = packagingService;
            _studioImageService = studioImageService;
            _blobStorageService = blobStorageService;
            _logger = logger;
        }

        private string GetRequestBaseUrl()
        {
            var request = HttpContext.Request;
            return $"{request.Scheme}://{request.Host.Value}";
        }

        private string? GetCurrentUserId()
        {
            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        private async Task<Seller?> GetCurrentSellerAsync(CancellationToken cancellationToken)
        {
            string? userId = GetCurrentUserId();
            if (string.IsNullOrWhiteSpace(userId)) return null;
            return await _db.Sellers.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);
        }

        private async Task EnrichExtractionWithCatalogStateAsync(
            AiPackagingExtractionDto extraction,
            CancellationToken cancellationToken)
        {
            if (!extraction.Success || string.IsNullOrWhiteSpace(extraction.ProductName)) return;

            try
            {
                string? unitSize = extraction.NetContent?.Value.HasValue == true
                    ? $"{extraction.NetContent.Value} {extraction.NetContent.Unit}".Trim()
                    : null;

                var existingMaster = await CatalogNormalizationHelper.FindExistingMasterAsync(
                    _db,
                    extraction.Barcode,
                    extraction.Brand,
                    extraction.ProductName,
                    unitSize,
                    asNoTracking: true,
                    cancellationToken);

                if (existingMaster != null)
                {
                    extraction.InMasterDb = true;
                    extraction.MasterProductId = existingMaster.Id;
                    if (!string.IsNullOrWhiteSpace(existingMaster.ImageUrl) &&
                        !extraction.SuggestedImages.Contains(existingMaster.ImageUrl))
                    {
                        extraction.SuggestedImages.Insert(0, existingMaster.ImageUrl);
                    }
                }

                var seller = await GetCurrentSellerAsync(cancellationToken);

                // Resolve Section: 1) Master Category Section, 2) AI-detected Section, 3) Category + ProductTitle inference
                var matchedCategory = existingMaster?.Category;
                string? aiOrInferredSectionName = !string.IsNullOrWhiteSpace(extraction.Section)
                    ? extraction.Section
                    : extraction.SectionName;
                if (string.IsNullOrWhiteSpace(aiOrInferredSectionName) ||
                    string.Equals(aiOrInferredSectionName.Trim(), "Grocery", StringComparison.OrdinalIgnoreCase))
                {
                    string inferredSlug = CatalogNormalizationHelper.InferSectionSlugFromProductAndCategory(
                        extraction.Category ?? matchedCategory?.Name,
                        extraction.ProductName);
                    if (inferredSlug != "grocery")
                    {
                        aiOrInferredSectionName = inferredSlug;
                    }
                }

                var resolvedSection = matchedCategory?.SectionId != null
                    ? await _db.Sections.AsNoTracking().FirstOrDefaultAsync(s => s.Id == matchedCategory.SectionId.Value, cancellationToken)
                    : await CatalogNormalizationHelper.ResolveSectionAsync(
                        _db,
                        null,
                        aiOrInferredSectionName,
                        extraction.Category ?? matchedCategory?.Name,
                        cancellationToken);

                extraction.SectionId = resolvedSection.Id;
                extraction.SectionName = resolvedSection.Name;

                if (seller != null)
                {
                    var (isAllowed, restrictionMsg, _) = await CatalogNormalizationHelper.CheckSellerSectionPermissionAsync(
                        _db,
                        seller.Id,
                        resolvedSection.Id,
                        resolvedSection.Name,
                        cancellationToken);

                    extraction.IsSectionAllowed = isAllowed;
                    extraction.SectionRestrictionMessage = restrictionMsg;

                    var existingSellerProd = await CatalogNormalizationHelper.FindExistingSellerProductAsync(
                        _db,
                        seller.Id,
                        existingMaster?.Id,
                        extraction.Barcode,
                        extraction.ProductName,
                        unitSize,
                        asNoTracking: true,
                        cancellationToken);

                    if (existingSellerProd != null)
                    {
                        extraction.InSellerStore = true;
                        extraction.SellerProductId = existingSellerProd.Id;
                        extraction.CurrentStorePrice = existingSellerProd.Price;
                        extraction.CurrentStoreDiscountPrice = existingSellerProd.DiscountPrice;
                        extraction.CurrentStoreStock = existingSellerProd.StockQuantity;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Notice: Post-AI catalog duplicate check skipped: {Message}", ex.Message);
            }
        }

        /// <summary>
        /// GET /api/v2/product-identity/lookup/{barcode}
        /// Step 2: Check Seller Store FIRST -> Global Master DB SECOND.
        /// </summary>
        [HttpGet("lookup/{barcode}")]
        public async Task<IActionResult> LookupBarcode(string barcode, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(barcode))
            {
                return BadRequest(new { success = false, message = "Barcode is required" });
            }

            try
            {
                var valResult = _barcodeValidator.Validate(barcode.Trim());
                string cleanBarcode = valResult.CleanBarcode;

                // 1️⃣ Check Logged-In Seller's Store Inventory FIRST
                var seller = await GetCurrentSellerAsync(cancellationToken);
                if (seller != null)
                {
                    var sellerProduct = await CatalogNormalizationHelper.FindExistingSellerProductAsync(
                        _db,
                        seller.Id,
                        masterProductId: null,
                        cleanBarcode,
                        productName: null,
                        unitSize: null,
                        asNoTracking: true,
                        cancellationToken);

                    if (sellerProduct != null)
                    {
                        _logger.LogInformation("🏪 [Seller Store Hit] Seller {SellerId} already owns '{Name}' (ID: {Id}, Barcode: {Barcode})",
                            seller.Id, sellerProduct.Name, sellerProduct.Id, cleanBarcode);

                        return Ok(new
                        {
                            success = true,
                            data = new ProductLookupResultDto
                            {
                                IsFound = true,
                                InSellerStore = true,
                                PromptPhotos = false,
                                Barcode = cleanBarcode,
                                MasterProductId = sellerProduct.MasterProductId,
                                SellerProductId = sellerProduct.Id,
                                CurrentStorePrice = sellerProduct.Price,
                                CurrentStoreDiscountPrice = sellerProduct.DiscountPrice,
                                CurrentStoreStock = sellerProduct.StockQuantity,
                                ProductName = sellerProduct.Name,
                                BrandName = sellerProduct.Brand?.Name ?? "Generic",
                                CategoryName = sellerProduct.Category?.Name ?? "General Grocery",
                                UnitSize = sellerProduct.UnitSize ?? "1 Unit",
                                Mrp = sellerProduct.SuggestedMrp ?? sellerProduct.Price,
                                ImageUrl = sellerProduct.ImageUrl ?? sellerProduct.MasterProduct?.ImageUrl,
                                BackImageUrl = sellerProduct.MasterProduct?.BackImageUrl,
                                Description = sellerProduct.Description ?? sellerProduct.MasterProduct?.Description,
                                Manufacturer = sellerProduct.MasterProduct?.Manufacturer,
                                HsnCode = sellerProduct.MasterProduct?.HsnCode,
                                Ingredients = sellerProduct.MasterProduct?.Ingredients,
                                MfgDate = sellerProduct.MfgDate?.ToString("dd/MM/yyyy") ?? sellerProduct.MasterProduct?.MfgDate,
                                ExpiryDate = sellerProduct.ExpiryDate?.ToString("dd/MM/yyyy") ?? sellerProduct.MasterProduct?.ExpiryDate,
                                BatchNumber = sellerProduct.BatchNumber ?? sellerProduct.MasterProduct?.BatchNumber,
                                Source = "Already in Your Store"
                            }
                        });
                    }
                }

                // 2️⃣ Check Global Master Database SECOND (0 AI cost)
                var existing = await CatalogNormalizationHelper.FindExistingMasterAsync(
                    _db,
                    cleanBarcode,
                    brandName: null,
                    productName: null,
                    unitSize: null,
                    asNoTracking: true,
                    cancellationToken);

                if (existing != null)
                {
                    _logger.LogInformation("✅ [Master DB Hit] Barcode {Barcode} found: '{Name}'", cleanBarcode, existing.Name);

                    var sec = existing.Category?.SectionId != null
                        ? await _db.Sections.AsNoTracking().FirstOrDefaultAsync(s => s.Id == existing.Category.SectionId.Value, cancellationToken)
                        : await CatalogNormalizationHelper.ResolveSectionAsync(_db, null, null, existing.Category?.Name, cancellationToken);

                    bool isSecAllowed = true;
                    string? secRestrictionMsg = null;
                    if (seller != null)
                    {
                        (isSecAllowed, secRestrictionMsg, _) = await CatalogNormalizationHelper.CheckSellerSectionPermissionAsync(
                            _db, seller.Id, sec.Id, sec.Name, cancellationToken);
                    }

                    return Ok(new
                    {
                        success = true,
                        data = new ProductLookupResultDto
                        {
                            IsFound = true,
                            InSellerStore = false,
                            PromptPhotos = false,
                            Barcode = cleanBarcode,
                            MasterProductId = existing.Id,
                            ProductName = existing.Name,
                            BrandName = existing.Brand?.Name ?? "Generic",
                            CategoryName = existing.Category?.Name ?? "General Grocery",
                            UnitSize = existing.UnitSize ?? "1 Unit",
                            Mrp = existing.SuggestedMrp,
                            ImageUrl = existing.ImageUrl,
                            BackImageUrl = existing.BackImageUrl,
                            Description = existing.Description,
                            Manufacturer = existing.Manufacturer,
                            HsnCode = existing.HsnCode,
                            Ingredients = existing.Ingredients,
                            MfgDate = existing.MfgDate,
                            ExpiryDate = existing.ExpiryDate,
                            BatchNumber = existing.BatchNumber,
                            Source = "Master Database",
                            SectionId = sec.Id,
                            SectionName = sec.Name,
                            IsSectionAllowed = isSecAllowed,
                            SectionRestrictionMessage = secRestrictionMsg
                        }
                    });
                }

                _logger.LogInformation("ℹ️ [Master DB Miss] Barcode {Barcode} not found. Prompting photos.", cleanBarcode);
                return Ok(new
                {
                    success = true,
                    data = new ProductLookupResultDto
                    {
                        IsFound = false,
                        InSellerStore = false,
                        PromptPhotos = true,
                        Barcode = cleanBarcode,
                        Source = "None"
                    }
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error identifying barcode {Barcode}", barcode);
                return StatusCode(500, new { success = false, message = $"Identification failed: {ex.Message}" });
            }
        }

        /// <summary>
        /// POST /api/v2/product-identity/extract-from-photos
        /// Step 3: AI extracts product details from Front and optional Back photos using Gemini Vision.
        /// Accepts either multipart form data OR Base64 JSON.
        /// </summary>
        [HttpPost("extract-from-photos")]
        [RequestSizeLimit(35_000_000)]
        public async Task<IActionResult> ExtractFromPhotos(
            [FromForm] string? barcode,
            [FromForm] IFormFile? frontPhoto,
            [FromForm] IFormFile? FrontImage,
            [FromForm] IFormFile? backPhoto,
            [FromForm] IFormFile? BackImage,
            CancellationToken cancellationToken)
        {
            var frontFile = frontPhoto ?? FrontImage;
            var backFile = backPhoto ?? BackImage;

            if (string.IsNullOrWhiteSpace(barcode))
            {
                return BadRequest(new { success = false, message = "Barcode is required" });
            }

            if (frontFile == null || frontFile.Length == 0)
            {
                return BadRequest(new { success = false, message = "Front packaging photo is required" });
            }

            string cleanBarcode = _barcodeValidator.Validate(barcode.Trim()).CleanBarcode;
            string baseUrl = GetRequestBaseUrl();

            try
            {
                _logger.LogInformation("📸 Running Dual-Photo AI extraction for barcode {Barcode}...", cleanBarcode);
                var extraction = await _packagingService.ExtractPackagingDetailsAsync(
                    cleanBarcode,
                    frontFile,
                    backFile,
                    baseUrl,
                    cancellationToken);

                await EnrichExtractionWithCatalogStateAsync(extraction, cancellationToken);

                return Ok(new
                {
                    success = extraction.Success,
                    data = extraction,
                    message = extraction.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during dual-photo packaging extraction for barcode {Barcode}", cleanBarcode);
                return StatusCode(500, new { success = false, message = $"AI extraction failed: {ex.Message}" });
            }
        }

        /// <summary>
        /// POST /api/v2/product-identity/extract-from-base64
        /// Base64 fallback endpoint for devices with multipart issues.
        /// </summary>
        [HttpPost("extract-from-base64")]
        [RequestSizeLimit(35_000_000)]
        public async Task<IActionResult> ExtractFromBase64(
            [FromBody] DualPhotoBase64RequestDto request,
            CancellationToken cancellationToken)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Barcode))
            {
                return BadRequest(new { success = false, message = "Barcode is required" });
            }

            if (string.IsNullOrWhiteSpace(request.FrontBase64))
            {
                return BadRequest(new { success = false, message = "FrontBase64 image is required" });
            }

            string cleanBarcode = _barcodeValidator.Validate(request.Barcode.Trim()).CleanBarcode;
            string baseUrl = GetRequestBaseUrl();

            try
            {
                // Convert Base64 to FormFiles
                var frontBytes = Convert.FromBase64String(CleanBase64(request.FrontBase64));
                var frontStream = new MemoryStream(frontBytes);
                var frontFormFile = new FormFile(frontStream, 0, frontBytes.Length, "frontPhoto", $"front_{cleanBarcode}.jpg")
                {
                    Headers = new HeaderDictionary(),
                    ContentType = "image/jpeg"
                };

                FormFile? backFormFile = null;
                MemoryStream? backStream = null;
                if (!string.IsNullOrWhiteSpace(request.BackBase64))
                {
                    var backBytes = Convert.FromBase64String(CleanBase64(request.BackBase64));
                    backStream = new MemoryStream(backBytes);
                    backFormFile = new FormFile(backStream, 0, backBytes.Length, "backPhoto", $"back_{cleanBarcode}.jpg")
                    {
                        Headers = new HeaderDictionary(),
                        ContentType = "image/jpeg"
                    };
                }

                _logger.LogInformation("📸 Running Dual-Photo Base64 AI extraction for barcode {Barcode}...", cleanBarcode);
                var extraction = await _packagingService.ExtractPackagingDetailsAsync(
                    cleanBarcode,
                    frontFormFile,
                    backFormFile,
                    baseUrl,
                    cancellationToken);

                await EnrichExtractionWithCatalogStateAsync(extraction, cancellationToken);

                return Ok(new
                {
                    success = extraction.Success,
                    data = extraction,
                    message = extraction.ErrorMessage
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error during dual-photo base64 AI extraction for barcode {Barcode}", cleanBarcode);
                return StatusCode(500, new { success = false, message = $"AI extraction failed: {ex.Message}" });
            }
        }

        private static string CleanBase64(string input)
        {
            if (input.Contains(","))
            {
                return input.Substring(input.IndexOf(",") + 1);
            }
            return input;
        }

        /// <summary>
        /// POST /api/v2/product-identity/save-master
        /// Step 5: Save approved product and verified packaging facts to dbo.MasterProducts.
        /// </summary>
        [HttpPost("save-master")]
        public async Task<IActionResult> SaveToMaster(
            [FromBody] SaveMasterProductRequestDto request,
            CancellationToken cancellationToken)
        {
            if (request == null || string.IsNullOrWhiteSpace(request.Barcode))
            {
                return BadRequest(new { success = false, message = "Barcode and valid product payload are required" });
            }

            if (string.IsNullOrWhiteSpace(request.ProductName))
            {
                return BadRequest(new { success = false, message = "Product Name is required" });
            }

            string cleanBarcode = _barcodeValidator.Validate(request.Barcode.Trim()).CleanBarcode;

            // Design Safeguard A: Check Barcode AND strict normalized (Brand + Name + UnitSize) so unbarcoded items don't duplicate
            var existing = await CatalogNormalizationHelper.FindExistingMasterAsync(
                _db,
                cleanBarcode,
                request.BrandName,
                request.ProductName,
                request.UnitSize,
                asNoTracking: false,
                cancellationToken);

            string? cachedFrontImageUrl = await CacheExternalImageAsync(request.ImageUrl);
            string? cachedBackImageUrl = await CacheExternalImageAsync(request.BackImageUrl);

            if (existing != null)
            {
                // Safely fill in missing barcode or missing image without overwriting verified catalog data
                bool updated = false;
                if ((string.IsNullOrWhiteSpace(existing.Barcode) || existing.Barcode.StartsWith("PACK", StringComparison.OrdinalIgnoreCase))
                    && CatalogNormalizationHelper.IsRealNumericBarcode(cleanBarcode))
                {
                    existing.Barcode = cleanBarcode;
                    updated = true;
                }
                if (string.IsNullOrWhiteSpace(existing.ImageUrl) && !string.IsNullOrWhiteSpace(cachedFrontImageUrl))
                {
                    existing.ImageUrl = cachedFrontImageUrl;
                    updated = true;
                }
                if (updated)
                {
                    existing.UpdatedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(cancellationToken);
                }

                _logger.LogInformation("Master product already exists for '{Name}' / barcode {Barcode} (ID: {Id})", existing.Name, cleanBarcode, existing.Id);
                return Ok(new
                {
                    success = true,
                    isExisting = true,
                    message = "Product already exists in Master Catalog. Returned existing record.",
                    masterProductId = existing.Id,
                    data = new
                    {
                        existing.Id,
                        existing.Barcode,
                        existing.Name,
                        existing.UnitSize,
                        existing.ImageUrl,
                        existing.SuggestedMrp
                    }
                });
            }

            // 1. Resolve or Create Brand & Category cleanly (including Section)
            var brand = await CatalogNormalizationHelper.ResolveOrCreateBrandAsync(_db, request.BrandName, cancellationToken);
            var category = await CatalogNormalizationHelper.ResolveOrCreateCategoryAsync(
                _db,
                request.CategoryName,
                request.SectionId,
                request.SectionName,
                cancellationToken);

            // 3. Create Master Product
            var master = new MasterProduct
            {
                Barcode = cleanBarcode,
                Name = request.ProductName.Trim(),
                BrandId = brand.Id,
                CategoryId = category.Id,
                UnitSize = string.IsNullOrWhiteSpace(request.UnitSize) ? "1 Unit" : request.UnitSize.Trim(),
                SuggestedMrp = request.Mrp > 0 ? request.Mrp : null,
                ImageUrl = cachedFrontImageUrl,
                BackImageUrl = cachedBackImageUrl,
                Description = request.Description,
                Manufacturer = request.Manufacturer,
                HsnCode = request.HsnCode,
                Ingredients = request.Ingredients,
                MfgDate = request.MfgDate,
                ExpiryDate = request.ExpiryDate,
                BatchNumber = request.BatchNumber,
                VerificationStatus = "Verified",
                ConfidenceScore = 1.0,
                IsApprovedByAdmin = true,
                CreatedAt = DateTime.UtcNow,
                LastVerifiedAt = DateTime.UtcNow
            };

            _db.MasterProducts.Add(master);
            await _db.SaveChangesAsync(cancellationToken);

            _logger.LogInformation("🎉 [Master DB Saved] New verified product '{Name}' (Barcode: {Barcode}, ID: {Id})", master.Name, master.Barcode, master.Id);

            return Ok(new
            {
                success = true,
                isExisting = false,
                message = "Product saved to Master Database! Future scans of this barcode will return immediately without AI.",
                masterProductId = master.Id,
                data = new
                {
                    master.Id,
                    master.Barcode,
                    master.Name,
                    master.UnitSize,
                    master.ImageUrl,
                    master.SuggestedMrp
                }
            });
        }

        private async Task<string?> CacheExternalImageAsync(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return null;
            string trimmed = url.Trim();
            if (trimmed.StartsWith("http", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.Contains("cloudinary.com", StringComparison.OrdinalIgnoreCase) &&
                !trimmed.Contains(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase))
            {
                var uploaded = await _blobStorageService.DownloadAndUploadFromUrlAsync(trimmed, "products");
                if (!string.IsNullOrWhiteSpace(uploaded)) return uploaded;
            }
            return trimmed;
        }

        /// <summary>
        /// GET /api/v2/product-identity/search-images?query=...
        /// Searches online retail & catalog product images based on extracted product information.
        /// </summary>
        [HttpGet("search-images")]
        public async Task<IActionResult> SearchProductImages(
            [FromQuery] string query,
            CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return BadRequest(new { success = false, message = "Search query is required" });
            }

            try
            {
                var images = await _studioImageService.SearchProductImagesByQueryAsync(query.Trim(), maxResults: 6, cancellationToken);
                return Ok(new
                {
                    success = images.Count > 0,
                    query = query.Trim(),
                    images
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error searching product images for query '{Query}'", query);
                return StatusCode(500, new { success = false, message = $"Image search failed: {ex.Message}" });
            }
        }
    }
}
