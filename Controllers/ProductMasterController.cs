using GroCartAPI.Database;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class ProductMasterController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        public ProductMasterController(ApplicationDbContext db)
        {
            _db = db;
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
                decimal cost = p.CostPrice > 0 ? p.CostPrice : (p.Price * 0.85m); // Fallback cost estimate if un-entered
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

            // Filter Results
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
        /// Option 1: Rectify individual product or variant price live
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

        /// <summary>
        /// POST /api/ProductMaster/bulk-upload
        /// Option 2: High-speed bulk uploader for 10,000+ products
        /// </summary>
        [HttpPost("bulk-upload")]
        public async Task<IActionResult> BulkUpload([FromBody] List<BulkProductUploadDto> productsDto)
        {
            if (productsDto == null || !productsDto.Any())
                return BadRequest(new { success = false, message = "No product data provided." });

            var defaultSellerId = await _db.Sellers.Select(s => s.Id).FirstOrDefaultAsync();
            if (defaultSellerId == Guid.Empty)
            {
                defaultSellerId = Guid.NewGuid();
            }

            int count = 0;
            foreach (var dto in productsDto)
            {
                decimal cost = dto.CostPrice > 0 ? dto.CostPrice : (dto.Price * 0.85m);
                var product = new Product
                {
                    Name = dto.Title,
                    CategoryId = dto.CategoryId,
                    BrandId = dto.BrandId,
                    SellerId = defaultSellerId,
                    Price = dto.Price,
                    DiscountPrice = dto.DiscountPrice,
                    CostPrice = cost,
                    StockQuantity = dto.StockQuantity > 0 ? dto.StockQuantity : 100,
                    UnitSize = dto.UnitSize ?? "1 Unit",
                    Description = dto.Description,
                    ImageUrl = dto.ImageUrl,
                    IsBestSelling = dto.IsBestSelling,
                    IsExclusive = dto.IsExclusive
                };

                _db.Products.Add(product);
                count++;
            }

            await _db.SaveChangesAsync();
            return Ok(new { success = true, message = $"Bulk uploaded {count} products successfully." });
        }
    }
}
