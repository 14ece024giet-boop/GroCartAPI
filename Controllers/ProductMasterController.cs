using GroCartAPI.Database;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Admin")]
    public class ProductMasterController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IExcelCatalogImportService _importService;
        private readonly IAdminCatalogCurationService _curationService;

        public ProductMasterController(
            ApplicationDbContext db, 
            IExcelCatalogImportService importService,
            IAdminCatalogCurationService curationService)
        {
            _db = db;
            _importService = importService;
            _curationService = curationService;
        }

        /// <summary>
        /// POST /api/ProductMaster/stage-excel
        /// Parse Excel file and stage products for 1-by-1 admin AI curation without directly committing to Master DB
        /// </summary>
        [HttpPost("stage-excel")]
        [RequestSizeLimit(100_000_000)]
        public async Task<IActionResult> StageExcel(IFormFile? file, [FromQuery] string? filePath = null)
        {
            try
            {
                if (file != null && file.Length > 0)
                {
                    using var stream = file.OpenReadStream();
                    var result = await _curationService.StageExcelCatalogAsync(stream);
                    return Ok(new { success = result.Success, data = result });
                }
                else if (!string.IsNullOrWhiteSpace(filePath))
                {
                    var result = await _curationService.StageLocalExcelFileAsync(filePath);
                    return Ok(new { success = result.Success, data = result });
                }

                return BadRequest(new { success = false, message = "Please provide an Excel file upload or local filePath." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Staging failed: {ex.Message}" });
            }
        }

        /// <summary>
        /// GET /api/ProductMaster/staging-queue
        /// Summary counts of pending, enriched, approved, and skipped items
        /// </summary>
        [HttpGet("staging-queue")]
        public async Task<IActionResult> GetStagingQueue()
        {
            try
            {
                var summary = await _curationService.GetStagingQueueSummaryAsync();
                return Ok(new { success = true, data = summary });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// GET /api/ProductMaster/staging-next
        /// Pull the next pending or enriched item for interactive admin review
        /// </summary>
        [HttpGet("staging-next")]
        public async Task<IActionResult> GetStagingNext()
        {
            try
            {
                var nextItem = await _curationService.GetNextPendingItemAsync();
                return Ok(new { success = true, data = nextItem });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/ProductMaster/enrich-staged/{id}
        /// Force re-fetch BWG / OpenFoodFacts / Gemini AI data & image for a staged item
        /// </summary>
        [HttpPost("enrich-staged/{id}")]
        public async Task<IActionResult> EnrichStagedItem(int id)
        {
            try
            {
                var item = await _curationService.EnrichStagedItemAsync(id);
                if (item == null)
                    return NotFound(new { success = false, message = "Staged item not found." });

                return Ok(new { success = true, data = item });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/ProductMaster/approve-staged/{id}
        /// Approve staged item with admin edits, commit to dbo.MasterProducts, and fetch next item
        /// </summary>
        [HttpPost("approve-staged/{id}")]
        public async Task<IActionResult> ApproveStagedItem(int id, [FromBody] ApproveStagedItemRequestDto dto)
        {
            try
            {
                var result = await _curationService.ApproveStagedItemAsync(id, dto);
                return Ok(new { success = result.Success, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/ProductMaster/skip-staged/{id}
        /// Skip staged item and return the next pending item
        /// </summary>
        [HttpPost("skip-staged/{id}")]
        public async Task<IActionResult> SkipStagedItem(int id)
        {
            try
            {
                var next = await _curationService.SkipStagedItemAsync(id);
                return Ok(new { success = true, message = "Item skipped.", nextItem = next });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/ProductMaster/pre-enrich-batch
        /// Background pre-enrich next N pending items so admin experiences zero wait time
        /// </summary>
        [HttpPost("pre-enrich-batch")]
        public async Task<IActionResult> PreEnrichBatch([FromQuery] int batchSize = 10)
        {
            try
            {
                var count = await _curationService.PreEnrichNextBatchAsync(batchSize);
                return Ok(new { success = true, countEnriched = count, message = $"Successfully pre-enriched {count} items." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }

        /// <summary>
        /// POST /api/ProductMaster/import-excel
        /// Bulk upload and ingest catalog from uploaded .xlsx Excel file into Global MasterProducts table
        /// </summary>
        [HttpPost("import-excel")]
        [RequestSizeLimit(100_000_000)] // 100MB
        public async Task<IActionResult> ImportExcel(IFormFile file)
        {
            if (file == null || file.Length == 0)
                return BadRequest(new { success = false, message = "No Excel file provided." });

            if (!file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
                return BadRequest(new { success = false, message = "Only .xlsx Excel files are supported." });

            try
            {
                using var stream = file.OpenReadStream();
                var result = await _importService.ImportMasterProductsFromExcelAsync(stream);
                return Ok(new { success = result.Success, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Import failed: {ex.Message}" });
            }
        }

        /// <summary>
        /// POST /api/ProductMaster/import-local-file
        /// Ingests catalog directly from a local .xlsx file path on the machine (for large 26,000+ row stocks)
        /// </summary>
        [HttpPost("import-local-file")]
        public async Task<IActionResult> ImportLocalFile([FromQuery] string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !System.IO.File.Exists(filePath))
                return BadRequest(new { success = false, message = $"File does not exist at '{filePath}'." });

            try
            {
                using var stream = System.IO.File.OpenRead(filePath);
                var result = await _importService.ImportMasterProductsFromExcelAsync(stream);
                return Ok(new { success = result.Success, data = result });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Import failed: {ex.Message}" });
            }
        }

        /// <summary>
        /// GET /api/ProductMaster/export-csv
        /// Exports the entire Global Master Catalog as a clean CSV file
        /// </summary>
        [HttpGet("export-csv")]
        public async Task<IActionResult> ExportCsv()
        {
            try
            {
                var bytes = await _importService.ExportMasterProductsToCsvAsync();
                var fileName = $"GroCart_MasterCatalog_{DateTime.UtcNow:yyyyMMdd_HHmmss}.csv";
                return File(bytes, "text/csv; charset=utf-8", fileName);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = $"Export failed: {ex.Message}" });
            }
        }

        /// <summary>
        /// GET /api/ProductMaster/search
        /// Fast search in Master Catalog by name or barcode (supports barcode scanner in seller app)
        /// </summary>
        [HttpGet("search")]
        public async Task<IActionResult> SearchMasterProducts([FromQuery] string query, [FromQuery] int limit = 20)
        {
            if (string.IsNullOrWhiteSpace(query))
                return BadRequest(new { success = false, message = "Query string cannot be empty." });

            var trimmed = query.Trim();
            var matches = await _db.MasterProducts
                .Include(m => m.Brand)
                .Include(m => m.Category)
                .Where(m => (m.Barcode != null && m.Barcode == trimmed) || EF.Functions.Like(m.Name, $"%{trimmed}%"))
                .OrderBy(m => m.Name)
                .Take(limit)
                .Select(m => new
                {
                    m.Id,
                    m.Name,
                    m.Barcode,
                    m.ImageUrl,
                    CategoryName = m.Category != null ? m.Category.Name : "General",
                    CategoryId = m.CategoryId,
                    BrandName = m.Brand != null ? m.Brand.Name : "Generic",
                    BrandId = m.BrandId,
                    m.UnitSize,
                    m.SuggestedMrp,
                    m.Description,
                    m.CommissionPercent,
                    TotalSellersSelling = m.SellerProducts.Count
                })
                .ToListAsync();

            return Ok(new { success = true, count = matches.Count, data = matches });
        }

        /// <summary>
        /// GET /api/ProductMaster/all
        /// Returns all items in the Global Master Catalog
        /// </summary>
        [HttpGet("all")]
        public async Task<IActionResult> GetAllMasterProducts([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        {
            if (page < 1) page = 1;
            if (pageSize < 1 || pageSize > 500) pageSize = 50;

            var totalCount = await _db.MasterProducts.CountAsync();
            var masters = await _db.MasterProducts
                .Include(m => m.Brand)
                .Include(m => m.Category)
                .OrderBy(m => m.Name)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(m => new
                {
                    m.Id,
                    m.Name,
                    m.Barcode,
                    m.ImageUrl,
                    CategoryName = m.Category != null ? m.Category.Name : "General",
                    CategoryId = m.CategoryId,
                    BrandName = m.Brand != null ? m.Brand.Name : "Generic",
                    BrandId = m.BrandId,
                    m.UnitSize,
                    m.SuggestedMrp,
                    m.Description,
                    m.CommissionPercent,
                    m.IsApprovedByAdmin,
                    TotalSellersSelling = m.SellerProducts.Count,
                    m.CreatedAt
                })
                .ToListAsync();

            return Ok(new { success = true, totalCount, page, pageSize, data = masters });
        }

        /// <summary>
        /// POST /api/ProductMaster/create
        /// Adds a verified FMCG product directly into the Global Master Catalog
        /// </summary>
        [HttpPost("create")]
        public async Task<IActionResult> CreateMasterProduct([FromBody] MasterProductCreateDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { success = false, message = "Product name is required." });

            var master = new MasterProduct
            {
                Name = dto.Name.Trim(),
                Barcode = dto.Barcode?.Trim(),
                ImageUrl = dto.ImageUrl?.Trim(),
                CategoryId = dto.CategoryId,
                BrandId = dto.BrandId,
                UnitSize = dto.UnitSize?.Trim() ?? "1 Unit",
                SuggestedMrp = dto.SuggestedMrp,
                Description = dto.Description?.Trim(),
                IsApprovedByAdmin = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.MasterProducts.Add(master);
            await _db.SaveChangesAsync();

            return Ok(new { success = true, message = $"Master product '{master.Name}' created successfully!", data = master });
        }

        /// <summary>
        /// POST /api/ProductMaster/bulk-upload
        /// High-speed bulk uploader for Global Master Catalog
        /// </summary>
        [HttpPost("bulk-upload")]
        public async Task<IActionResult> BulkUpload([FromBody] List<BulkProductUploadDto> productsDto)
        {
            if (productsDto == null || !productsDto.Any())
                return BadRequest(new { success = false, message = "No product data provided." });

            int count = 0;
            foreach (var dto in productsDto)
            {
                var master = new MasterProduct
                {
                    Name = dto.Title,
                    CategoryId = dto.CategoryId,
                    BrandId = dto.BrandId,
                    SuggestedMrp = dto.Price,
                    UnitSize = dto.UnitSize ?? "1 Unit",
                    Description = dto.Description,
                    ImageUrl = dto.ImageUrl,
                    IsApprovedByAdmin = true,
                    CreatedAt = DateTime.UtcNow
                };

                _db.MasterProducts.Add(master);
                count++;
            }

            await _db.SaveChangesAsync();
            return Ok(new { success = true, message = $"Bulk uploaded {count} master products successfully." });
        }

        /// <summary>
        /// GET /api/ProductMaster/pending-submissions
        /// Lists all custom/local products submitted by sellers awaiting Admin review for Master DB promotion
        /// </summary>
        [HttpGet("pending-submissions")]
        public async Task<IActionResult> GetPendingSubmissions()
        {
            var pending = await _db.Products
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.Seller)
                .Where(p => !p.IsMasterProduct && p.MasterProductId == null)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Barcode,
                    p.ImageUrl,
                    CategoryName = p.Category != null ? p.Category.Name : "General",
                    CategoryId = p.CategoryId,
                    BrandName = p.Brand != null ? p.Brand.Name : "Generic",
                    BrandId = p.BrandId,
                    p.UnitSize,
                    p.Price,
                    p.DiscountPrice,
                    p.SuggestedMrp,
                    p.Description,
                    StoreName = p.Seller != null ? p.Seller.StoreName : "Unknown Store",
                    p.CreatedAt
                })
                .ToListAsync();

            return Ok(new { success = true, count = pending.Count, data = pending });
        }

        /// <summary>
        /// POST /api/ProductMaster/approve-to-master/{id}
        /// Promotes a seller-submitted custom product into the Global MasterProducts table and links the seller's inventory row.
        /// </summary>
        [HttpPost("approve-to-master/{id}")]
        public async Task<IActionResult> ApproveToMaster(int id, [FromBody] MasterApprovalDto? dto)
        {
            var product = await _db.Products.FindAsync(id);
            if (product == null)
            {
                return NotFound(new { success = false, message = "Product not found." });
            }

            string standardName = dto?.StandardTitle?.Trim() ?? product.Name;
            string? barcode = dto?.Barcode?.Trim() ?? product.Barcode;
            string? imageUrl = dto?.ImageUrl?.Trim() ?? product.ImageUrl;
            int categoryId = (dto?.CategoryId.HasValue == true && dto.CategoryId.Value > 0) ? dto.CategoryId.Value : product.CategoryId;
            int brandId = (dto?.BrandId.HasValue == true && dto.BrandId.Value > 0) ? dto.BrandId.Value : product.BrandId;
            string unitSize = dto?.UnitSize?.Trim() ?? product.UnitSize ?? "1 Unit";
            decimal? suggestedMrp = dto?.SuggestedMrp ?? product.SuggestedMrp ?? product.Price;
            string? description = product.Description;

            // 1. Create or find MasterProduct
            MasterProduct? existingMaster = null;
            if (!string.IsNullOrWhiteSpace(barcode))
            {
                existingMaster = await _db.MasterProducts.FirstOrDefaultAsync(m => m.Barcode == barcode);
            }

            if (existingMaster == null)
            {
                existingMaster = new MasterProduct
                {
                    Name = standardName,
                    Barcode = barcode,
                    ImageUrl = imageUrl,
                    CategoryId = categoryId,
                    BrandId = brandId,
                    UnitSize = unitSize,
                    SuggestedMrp = suggestedMrp,
                    Description = description,
                    IsApprovedByAdmin = true,
                    CreatedAt = DateTime.UtcNow
                };
                _db.MasterProducts.Add(existingMaster);
                await _db.SaveChangesAsync();
            }

            // 2. Link Seller's Product to MasterProductId
            product.MasterProductId = existingMaster.Id;
            product.IsApprovedByAdmin = true;
            product.IsMasterProduct = true;
            if (suggestedMrp.HasValue) product.SuggestedMrp = suggestedMrp.Value;

            await _db.SaveChangesAsync();
            return Ok(new
            {
                success = true,
                message = $"Product '{standardName}' promoted to Global Master Catalog successfully!",
                masterProductId = existingMaster.Id
            });
        }

        /// <summary>
        /// POST /api/ProductMaster/reject/{id}
        /// Keeps product as store-only or removes it
        /// </summary>
        [HttpPost("reject/{id}")]
        public async Task<IActionResult> RejectSubmission(int id, [FromQuery] bool deleteProduct = false)
        {
            var product = await _db.Products.FindAsync(id);
            if (product == null) return NotFound(new { success = false, message = "Product not found." });

            if (deleteProduct)
            {
                _db.Products.Remove(product);
            }
            else
            {
                product.MasterProductId = null;
                product.IsMasterProduct = false;
                product.IsApprovedByAdmin = false; // Store only
            }

            await _db.SaveChangesAsync();
            return Ok(new { success = true, message = deleteProduct ? "Product deleted." : "Product kept as store-only." });
        }

        /// <summary>
        /// GET /api/ProductMaster/margin-audit
        /// Audit Control Tower Dashboard: Filter catalog items by profit health status (LowMargin, BelowCost, Healthy)
        /// </summary>
        [HttpGet("margin-audit")]
        public async Task<IActionResult> GetMarginAudit(
            [FromQuery] string? healthStatus = null,
            [FromQuery] int? categoryId = null,
            [FromQuery] decimal? maxMarginPercent = null)
        {
            var query = _db.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Include(p => p.Variants)
                .AsNoTracking();

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }

            var products = await query.ToListAsync();
            var auditItems = new List<MarginAuditItemDto>();

            foreach (var p in products)
            {
                var catRules = CategoryRuleResolver.GetRules(p.Category?.ProfileType ?? CategoryProfileType.DefaultGeneralFMCG);
                decimal minMarginFloor = p.MinMarginPercent ?? catRules.MinMarginPercent;

                // Process Parent / Single Item
                decimal effectivePrice = p.DiscountPrice > 0 ? p.DiscountPrice : p.Price;
                decimal cost = p.CostPrice > 0 ? p.CostPrice : (p.Price * 0.85m);
                decimal profitRupees = effectivePrice - cost;
                decimal marginPct = effectivePrice > 0 ? (profitRupees / effectivePrice) * 100m : 0m;
                var status = CategoryRuleResolver.EvaluateMarginHealth(cost, effectivePrice, minMarginFloor);

                var parentDto = new MarginAuditItemDto
                {
                    ProductId = p.Id,
                    VariantId = null,
                    Name = p.Name,
                    CategoryName = p.Category?.Name ?? "Uncategorized",
                    BrandName = p.Brand?.Name ?? "General",
                    UnitSize = p.UnitSize ?? "1 Unit",
                    CostPrice = cost,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    EffectiveSellingPrice = effectivePrice,
                    ProfitAmountRupees = Math.Round(profitRupees, 2),
                    ProfitMarginPercent = Math.Round(marginPct, 2),
                    MinMarginPercentFloor = minMarginFloor,
                    HealthStatus = status.ToString(),
                    HealthBadgeIcon = status == MarginHealthStatus.Healthy ? "🟢" : status == MarginHealthStatus.LowMarginWarning ? "🟡" : "🔴",
                    StockQuantity = p.StockQuantity,
                    IsLowStock = p.StockQuantity <= p.ReorderThreshold,
                    ShowUrgencyBadge = p.StockQuantity <= 3 && p.StockQuantity > 0
                };

                auditItems.Add(parentDto);

                // Process Child Variants if any
                foreach (var v in p.Variants)
                {
                    decimal vEffectivePrice = v.DiscountPrice > 0 ? v.DiscountPrice : v.Price;
                    decimal vCost = v.CostPrice > 0 ? v.CostPrice : (v.Price * 0.85m);
                    decimal vProfitRupees = vEffectivePrice - vCost;
                    decimal vMarginPct = vEffectivePrice > 0 ? (vProfitRupees / vEffectivePrice) * 100m : 0m;
                    var vStatus = CategoryRuleResolver.EvaluateMarginHealth(vCost, vEffectivePrice, minMarginFloor);

                    auditItems.Add(new MarginAuditItemDto
                    {
                        ProductId = p.Id,
                        VariantId = v.Id,
                        Name = $"{p.Name} ({v.UnitSize})",
                        CategoryName = p.Category?.Name ?? "Uncategorized",
                        BrandName = p.Brand?.Name ?? "General",
                        UnitSize = v.UnitSize,
                        CostPrice = vCost,
                        Price = v.Price,
                        DiscountPrice = v.DiscountPrice,
                        EffectiveSellingPrice = vEffectivePrice,
                        ProfitAmountRupees = Math.Round(vProfitRupees, 2),
                        ProfitMarginPercent = Math.Round(vMarginPct, 2),
                        MinMarginPercentFloor = minMarginFloor,
                        HealthStatus = vStatus.ToString(),
                        HealthBadgeIcon = vStatus == MarginHealthStatus.Healthy ? "🟢" : vStatus == MarginHealthStatus.LowMarginWarning ? "🟡" : "🔴",
                        StockQuantity = v.StockQuantity,
                        IsLowStock = v.StockQuantity <= v.ReorderThreshold,
                        ShowUrgencyBadge = v.StockQuantity <= 3 && v.StockQuantity > 0
                    });
                }
            }

            if (!string.IsNullOrWhiteSpace(healthStatus))
            {
                auditItems = auditItems.Where(i => i.HealthStatus.Equals(healthStatus, StringComparison.OrdinalIgnoreCase)).ToList();
            }

            if (maxMarginPercent.HasValue)
            {
                auditItems = auditItems.Where(i => i.ProfitMarginPercent <= maxMarginPercent.Value).ToList();
            }

            var response = new MarginAuditResponseDto
            {
                TotalItemsAudited = auditItems.Count,
                HealthyCount = auditItems.Count(i => i.HealthStatus == "Healthy"),
                LowMarginCount = auditItems.Count(i => i.HealthStatus == "LowMarginWarning"),
                BelowCostCount = auditItems.Count(i => i.HealthStatus == "BelowCostDanger"),
                Items = auditItems
            };

            return Ok(new { success = true, data = response });
        }

        /// <summary>
        /// PUT /api/ProductMaster/update-price
        /// Rectify individual product or variant price live
        /// </summary>
        [HttpPut("update-price")]
        public async Task<IActionResult> UpdatePrice([FromBody] UpdateProductPriceDto dto)
        {
            if (dto.ProductId <= 0) return BadRequest(new { success = false, message = "Invalid ProductId." });

            if (dto.VariantId.HasValue && dto.VariantId.Value > 0)
            {
                var variant = await _db.ProductVariants.FindAsync(dto.VariantId.Value);
                if (variant == null) return NotFound(new { success = false, message = "Variant not found." });

                variant.CostPrice = dto.CostPrice;
                variant.Price = dto.Price;
                variant.DiscountPrice = dto.DiscountPrice;
            }
            else
            {
                var product = await _db.Products.FindAsync(dto.ProductId);
                if (product == null) return NotFound(new { success = false, message = "Product not found." });

                product.CostPrice = dto.CostPrice;
                product.Price = dto.Price;
                product.DiscountPrice = dto.DiscountPrice;
            }

            await _db.SaveChangesAsync();
            return Ok(new { success = true, message = "Price updated successfully." });
        }
    }

    public class MasterApprovalDto
    {
        public string? StandardTitle { get; set; }
        public string? Barcode { get; set; }
        public string? ImageUrl { get; set; }
        public decimal? SuggestedMrp { get; set; }
        public int? CategoryId { get; set; }
        public int? BrandId { get; set; }
        public string? UnitSize { get; set; }
    }

    public class MasterProductCreateDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public string? ImageUrl { get; set; }
        public int CategoryId { get; set; }
        public int BrandId { get; set; }
        public string? UnitSize { get; set; }
        public decimal? SuggestedMrp { get; set; }
        public string? Description { get; set; }
    }
}
