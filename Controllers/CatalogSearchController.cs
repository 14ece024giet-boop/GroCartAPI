using System.Text.RegularExpressions;
using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CatalogSearchController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly ISaiSupermarketCatalogService _saiCatalogService;
        private readonly IBwgCatalogService _bwgCatalogService;
        private readonly IAiProductCatalogService _aiCatalogService;
        private readonly IBlobStorageService _blobStorageService;
        private readonly ILogger<CatalogSearchController> _logger;

        public CatalogSearchController(
            ApplicationDbContext db,
            ISaiSupermarketCatalogService saiCatalogService,
            IBwgCatalogService bwgCatalogService,
            IAiProductCatalogService aiCatalogService,
            IBlobStorageService blobStorageService,
            ILogger<CatalogSearchController> logger)
        {
            _db = db;
            _saiCatalogService = saiCatalogService;
            _bwgCatalogService = bwgCatalogService;
            _aiCatalogService = aiCatalogService;
            _blobStorageService = blobStorageService;
            _logger = logger;
        }

        private string ResolveDynamicImageUrl(string? rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return "";
            if (rawUrl.Contains("cloudinary.com") || rawUrl.Contains("unsplash.com") || rawUrl.Contains("blob.core.windows.net"))
                return rawUrl;

            var request = HttpContext.Request;
            var scheme = request.Scheme;
            var host = request.Host.Value;
            var baseUrl = $"{scheme}://{host}";

            var uploadsIdx = rawUrl.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
            if (uploadsIdx >= 0)
            {
                return $"{baseUrl}{rawUrl.Substring(uploadsIdx)}";
            }
            if (rawUrl.StartsWith("http://10.") || rawUrl.StartsWith("http://localhost") || rawUrl.StartsWith("http://192.168."))
            {
                var urlPath = Regex.Replace(rawUrl, @"^https?://[^/]+", "");
                return $"{baseUrl}{urlPath}";
            }
            return rawUrl;
        }

        /// <summary>
        /// Self-Learning 4-Tier Catalog Search & Auto-Cloud Ingestion:
        /// Tier 1: GroCart Master DB (0 cost, <50ms) -> If force=false and verified
        /// Tier 2: Sai Supermarket (saisupermarket.in) -> Exact Indian supermarket retail catalog (real photo, exact MRP) + Studio Packshot
        /// Tier 3: Bharat Wholesale Grocery (bwg.co.in) -> Saves image to cloud, creates MasterProduct
        /// Tier 4: Gemini AI Smart Suggest -> Saves image to cloud, creates MasterProduct (No duplicate AI calls!)
        /// Tier 5: Fallback to Manual Local Entry
        /// </summary>
        [HttpGet("search")]
        public async Task<IActionResult> Search([FromQuery] string query, [FromQuery] bool force = false)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return BadRequest(new { success = false, message = "Search query cannot be empty." });
            }

            string cleanQuery = query.Trim();
            bool isBarcode = Regex.IsMatch(cleanQuery, @"^\d{6,14}$");

            _logger.LogInformation("🔍 [CatalogSearch] Searching '{Query}' (IsBarcode: {IsBarcode}, Force: {Force})", cleanQuery, isBarcode, force);

            // =========================================================
            // 🌟 Tier 1: GroCart Master DB (Primary & Instant unless force=true)
            // =========================================================
            if (!force)
            {
                try
                {
                    MasterProduct? masterMatch = null;
                    if (isBarcode)
                    {
                        masterMatch = await _db.MasterProducts
                            .Include(p => p.Brand)
                            .Include(p => p.Category)
                            .FirstOrDefaultAsync(p => p.Barcode == cleanQuery);
                    }
                    else
                    {
                        masterMatch = await _db.MasterProducts
                            .Include(p => p.Brand)
                            .Include(p => p.Category)
                            .FirstOrDefaultAsync(p => EF.Functions.Like(p.Name, $"%{cleanQuery}%") || (p.Brand != null && EF.Functions.Like(p.Brand.Name, $"%{cleanQuery}%")));
                    }

                    if (masterMatch != null)
                    {
                        // If MasterProduct exists but lacks an image, auto-enrich in background or inline
                        if (string.IsNullOrWhiteSpace(masterMatch.ImageUrl))
                        {
                            try
                            {
                                var saiEnrich = await _saiCatalogService.FindBestMatchAsync(cleanQuery);
                                string? enrichImg = await _aiCatalogService.FindStudioPackshotUrlAsync(saiEnrich?.Brand ?? masterMatch.Brand?.Name ?? "", masterMatch.Name, masterMatch.UnitSize ?? "1 Unit");
                                if (string.IsNullOrWhiteSpace(enrichImg))
                                {
                                    enrichImg = saiEnrich?.ImageUrl;
                                }

                                if (!string.IsNullOrWhiteSpace(enrichImg))
                                {
                                    var cloudUrl = await _blobStorageService.DownloadAndUploadFromUrlAsync(enrichImg);
                                    if (!string.IsNullOrWhiteSpace(cloudUrl))
                                    {
                                        masterMatch.ImageUrl = cloudUrl;
                                        await _db.SaveChangesAsync();
                                        _logger.LogInformation("📸 [Auto-Enriched Image] Cached cloud image for '{Name}' -> {Url}", masterMatch.Name, cloudUrl);
                                    }
                                }
                            }
                            catch (Exception enrichEx)
                            {
                                _logger.LogWarning("Notice: Could not auto-enrich image: {Message}", enrichEx.Message);
                            }
                        }

                        var masterResult = new BarcodeProductResultDto
                        {
                            Found = true,
                            Source = "Master Catalog (Verified)",
                            Barcode = masterMatch.Barcode ?? cleanQuery,
                            Name = masterMatch.Name,
                            BrandName = masterMatch.Brand?.Name ?? "Generic",
                            CategoryName = masterMatch.Category?.Name ?? "General Grocery",
                            UnitSize = masterMatch.UnitSize ?? "1 Unit",
                            ImageUrl = ResolveDynamicImageUrl(masterMatch.ImageUrl),
                            SuggestedMrp = masterMatch.SuggestedMrp ?? 0,
                            Description = masterMatch.Description ?? $"{masterMatch.Name} - Verified Master Catalog item."
                        };

                        _logger.LogInformation("✅ [CatalogSearch Match MasterDB] Found: '{Name}' (MRP: {Mrp})", masterResult.Name, masterResult.SuggestedMrp);
                        return Ok(new { success = true, source = "MasterDB", message = "Product found in GroCart Master Catalog!", data = masterResult });
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ [CatalogSearch Tier 1 Notice] Master DB search failed, falling back to Tier 2.");
                }
            }

            // =========================================================
            // 🧠 Tier 2: Gemini AI Smart Suggest (Intelligent Recognition & Studio Packshot)
            // =========================================================
            try
            {
                var aiMatch = await _aiCatalogService.FindProductImageAndDetailsAsync(cleanQuery);
                if (aiMatch != null && aiMatch.Success && !string.IsNullOrWhiteSpace(aiMatch.Title))
                {
                    string cloudImageUrl = aiMatch.ImageUrl;
                    if (!string.IsNullOrWhiteSpace(aiMatch.ImageUrl))
                    {
                        var uploaded = await _blobStorageService.DownloadAndUploadFromUrlAsync(aiMatch.ImageUrl);
                        if (!string.IsNullOrWhiteSpace(uploaded)) cloudImageUrl = uploaded;
                    }

                    // Auto-stage for Admin Approval so Master Catalog is protected
                    await AutoStageForAdminApprovalAsync(aiMatch.Title, isBarcode ? cleanQuery : null, aiMatch.Brand, aiMatch.Category, aiMatch.UnitSize, aiMatch.EstimatedMrp, cloudImageUrl, aiMatch.Description);

                    var aiResult = new BarcodeProductResultDto
                    {
                        Found = true,
                        Source = "Gemini AI Smart Suggest",
                        Barcode = cleanQuery,
                        Name = aiMatch.Title,
                        BrandName = aiMatch.Brand,
                        CategoryName = aiMatch.Category,
                        UnitSize = aiMatch.UnitSize,
                        ImageUrl = ResolveDynamicImageUrl(cloudImageUrl),
                        SuggestedMrp = aiMatch.EstimatedMrp,
                        Description = aiMatch.Description
                    };

                    _logger.LogInformation("✅ [CatalogSearch Match AI] Staged for Admin Review: '{Name}' (MRP: {Mrp})", aiResult.Name, aiResult.SuggestedMrp);
                    return Ok(new { success = true, source = "GeminiAI", message = "Product auto-generated & staged for Admin approval!", data = aiResult });
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ [CatalogSearch Tier 3 Notice] AI Smart Suggest failed, falling back to Tier 4.");
            }

            // =========================================================
            // ✏️ Tier 4: Fallback to Manual Local Entry
            // =========================================================
            _logger.LogInformation("ℹ️ [CatalogSearch No Match] Query '{Query}' requires manual entry.", cleanQuery);
            return Ok(new
            {
                success = false,
                source = "Manual",
                message = "Product not found in catalog or AI database. You can add it as a Custom Local Product.",
                data = new BarcodeProductResultDto
                {
                    Found = false,
                    Barcode = isBarcode ? cleanQuery : "",
                    Name = isBarcode ? "" : cleanQuery,
                    BrandName = "",
                    CategoryName = "General Grocery",
                    UnitSize = "1 Unit",
                    ImageUrl = "",
                    SuggestedMrp = 0
                }
            });
        }

        private async Task AutoStageForAdminApprovalAsync(
            string title,
            string? barcode,
            string brandName,
            string categoryName,
            string unitSize,
            decimal mrp,
            string? imageUrl,
            string? description)
        {
            try
            {
                string? cleanBc = string.IsNullOrWhiteSpace(barcode) ? null : barcode.Trim();
                if (!string.IsNullOrEmpty(cleanBc))
                {
                    var existsStaged = await _db.StagedProducts.AnyAsync(s => s.Barcode == cleanBc);
                    var existsMaster = await _db.MasterProducts.AnyAsync(m => m.Barcode == cleanBc);
                    if (existsStaged || existsMaster) return;
                }

                var staged = new StagedProduct
                {
                    RawName = title.Trim(),
                    ResolvedTitle = title.Trim(),
                    Barcode = cleanBc,
                    BrandName = !string.IsNullOrWhiteSpace(brandName) ? brandName.Trim() : "Generic",
                    CategoryName = !string.IsNullOrWhiteSpace(categoryName) ? categoryName.Trim() : "General Grocery",
                    UnitSize = !string.IsNullOrWhiteSpace(unitSize) ? unitSize.Trim() : "1 Unit",
                    SuggestedMrp = mrp > 0 ? mrp : null,
                    ImageUrl = imageUrl,
                    Description = description ?? $"{title} - Pending Admin Verification.",
                    Status = "Pending",
                    Source = "CatalogSearch AI",
                    CreatedAt = DateTime.UtcNow
                };

                _db.StagedProducts.Add(staged);
                await _db.SaveChangesAsync();
                _logger.LogInformation("📋 [Auto-Staged for Admin Approval] '{Title}' added to StagedProducts queue.", staged.RawName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Notice: Staging product for admin review skipped: {Message}", ex.Message);
            }
        }
    }
}
