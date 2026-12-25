using System.Security.Claims;
using GroCartAPI.Database;
using GroCartAPI.Helper;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/seller/inventory")]
    [Authorize(Roles = "Seller,Admin")]
    public class SellerInventoryController : ControllerBase
    {
        private readonly ApplicationDbContext _dbContext;

        public SellerInventoryController(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        /// <summary>
        /// Lists ONLY products owned by the logged-in Seller that belong to their Admin-allowed Sections.
        /// </summary>
        [HttpGet("my-products")]
        [Authorize]
        public async Task<IActionResult> GetMyStoreInventory(CancellationToken cancellationToken)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new { success = false, message = "User not authorized" });

            var seller = await _dbContext.Sellers
                .AsNoTracking()
                .Include(s => s.AllowedSections)
                .ThenInclude(ss => ss.Section)
                .FirstOrDefaultAsync(s => s.UserId == userId, cancellationToken);

            if (seller == null)
                return Ok(new { success = true, allowedSections = Array.Empty<object>(), data = Array.Empty<object>() });

            var allowedSections = seller.AllowedSections
                .Where(ss => ss.Section != null && ss.Section.IsActive)
                .Select(ss => ss.Section!)
                .OrderBy(s => s.DisplayOrder)
                .Select(s => new { s.Id, s.Name, s.Slug })
                .ToList();

            var allowedSectionIds = allowedSections.Select(s => s.Id).ToHashSet();

            var products = await _dbContext.Products
                .AsNoTracking()
                .Include(p => p.Brand)
                .Include(p => p.Category)
                    .ThenInclude(c => c!.Section)
                .Where(p => p.SellerId == seller.Id &&
                    (p.Category == null || p.Category.SectionId == null || allowedSectionIds.Contains(p.Category.SectionId.Value)))
                .OrderByDescending(p => p.Id)
                .Select(p => new
                {
                    p.Id,
                    p.Name,
                    p.Price,
                    p.DiscountPrice,
                    p.StockQuantity,
                    p.ImageUrl,
                    p.UnitSize,
                    BrandName = p.Brand != null ? p.Brand.Name : "Generic",
                    CategoryName = p.Category != null ? p.Category.Name : "General",
                    SectionId = p.Category != null ? p.Category.SectionId : null,
                    SectionName = p.Category != null && p.Category.Section != null ? p.Category.Section.Name : "Grocery"
                })
                .ToListAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                sellerId = seller.Id,
                storeName = seller.StoreName,
                allowedSections,
                data = products
            });
        }

        /// <summary>
        /// 1-Tap Quick Stock Switch (In-Stock / Out-of-Stock)
        /// </summary>
        [HttpPut("{productId}/toggle-stock")]
        [Authorize]
        public async Task<IActionResult> ToggleStock(int productId, [FromQuery] bool? inStock, CancellationToken cancellationToken)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new { success = false, message = "User not authorized" });

            var product = await _dbContext.Products
                .Include(p => p.Seller)
                .Include(p => p.Category)
                    .ThenInclude(c => c!.Section)
                .FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);

            if (product == null)
                return NotFound(new { success = false, message = "Product not found" });

            if (product.Seller != null && product.Seller.UserId != userId)
                return Forbid();

            if (product.SellerId != Guid.Empty && product.Category?.SectionId != null)
            {
                var (isAllowed, err, _) = await CatalogNormalizationHelper.CheckSellerSectionPermissionAsync(
                    _dbContext, product.SellerId, product.Category.SectionId, product.Category.Section?.Name, cancellationToken);
                if (!isAllowed)
                    return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = err });
            }

            if (inStock.HasValue)
            {
                product.StockQuantity = inStock.Value ? Math.Max(product.StockQuantity, 10) : 0;
            }
            else
            {
                product.StockQuantity = product.StockQuantity > 0 ? 0 : 50;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = product.StockQuantity > 0 ? "Product marked In Stock" : "Product marked Out of Stock",
                productId = product.Id,
                inStock = product.StockQuantity > 0,
                stockQuantity = product.StockQuantity
            });
        }

        /// <summary>
        /// Restock & Update Price/Batch/Expiry for an existing product in the Seller's Store
        /// </summary>
        [HttpPut("{productId}/restock")]
        [Authorize]
        public async Task<IActionResult> RestockAndUpdate(
            int productId,
            [FromBody] RestockProductDto dto,
            CancellationToken cancellationToken)
        {
            if (dto == null)
            {
                return BadRequest(new { success = false, message = "Restock payload is required" });
            }

            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new { success = false, message = "User not authorized" });
            }

            var product = await _dbContext.Products
                .Include(p => p.Seller)
                .Include(p => p.Category)
                    .ThenInclude(c => c!.Section)
                .FirstOrDefaultAsync(p => p.Id == productId, cancellationToken);

            if (product == null)
            {
                return NotFound(new { success = false, message = "Product not found in store" });
            }

            if (product.Seller?.UserId != userId)
            {
                return Forbid();
            }

            if (product.Category?.SectionId != null)
            {
                var (isAllowed, sectionErr, _) = await CatalogNormalizationHelper.CheckSellerSectionPermissionAsync(
                    _dbContext, product.SellerId, product.Category.SectionId, product.Category.Section?.Name, cancellationToken);
                if (!isAllowed)
                {
                    return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = sectionErr });
                }
            }

            if (dto.SetStockQuantity.HasValue && dto.SetStockQuantity.Value >= 0)
            {
                product.StockQuantity = dto.SetStockQuantity.Value;
            }
            else if (dto.AddStockQuantity.HasValue && dto.AddStockQuantity.Value != 0)
            {
                product.StockQuantity = Math.Max(0, product.StockQuantity + dto.AddStockQuantity.Value);
            }

            if (dto.Price.HasValue && dto.Price.Value > 0)
            {
                product.Price = dto.Price.Value;
                product.SuggestedMrp = dto.Price.Value;
            }

            if (dto.DiscountPrice.HasValue && dto.DiscountPrice.Value > 0)
            {
                product.DiscountPrice = dto.DiscountPrice.Value;
            }

            if (!string.IsNullOrWhiteSpace(dto.BatchNumber))
            {
                product.BatchNumber = dto.BatchNumber.Trim();
            }

            var parsedMfg = CatalogNormalizationHelper.ParseFlexibleDate(dto.MfgDate);
            if (parsedMfg.HasValue)
            {
                product.MfgDate = parsedMfg.Value;
            }

            var parsedExp = CatalogNormalizationHelper.ParseFlexibleDate(dto.ExpiryDate);
            if (parsedExp.HasValue)
            {
                product.ExpiryDate = parsedExp.Value;
            }

            var defaultVariant = await _dbContext.ProductVariants
                .FirstOrDefaultAsync(v => v.ProductId == product.Id && v.IsDefault, cancellationToken);
            if (defaultVariant != null)
            {
                defaultVariant.StockQuantity = product.StockQuantity;
                defaultVariant.Price = product.Price;
                defaultVariant.DiscountPrice = product.DiscountPrice;
            }

            await _dbContext.SaveChangesAsync(cancellationToken);

            return Ok(new
            {
                success = true,
                message = $"Updated '{product.Name}' — Total Stock: {product.StockQuantity}, Selling Price: ₹{product.DiscountPrice}",
                productId = product.Id,
                stockQuantity = product.StockQuantity,
                price = product.Price,
                discountPrice = product.DiscountPrice,
                batchNumber = product.BatchNumber,
                mfgDate = product.MfgDate?.ToString("dd/MM/yyyy"),
                expiryDate = product.ExpiryDate?.ToString("dd/MM/yyyy")
            });
        }

        /// <summary>
        /// Bulk Stock & Price Update (from sheets like stock_81.xlsx)
        /// </summary>
        [HttpPost("bulk-sync")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> BulkSyncStock([FromBody] List<BulkStockItemDto> items)
        {
            if (items == null || !items.Any())
                return BadRequest(new { success = false, message = "No items provided" });

            int updatedCount = 0;
            foreach (var item in items)
            {
                Product? product = null;
                if (!string.IsNullOrEmpty(item.ProductName))
                {
                    product = await _dbContext.Products.FirstOrDefaultAsync(p => p.Name.ToLower() == item.ProductName.ToLower().Trim());
                }

                if (product != null)
                {
                    if (item.StockQuantity.HasValue) product.StockQuantity = item.StockQuantity.Value;
                    if (item.Price.HasValue && item.Price.Value > 0) product.Price = item.Price.Value;
                    if (item.DiscountPrice.HasValue && item.DiscountPrice.Value > 0) product.DiscountPrice = item.DiscountPrice.Value;
                    updatedCount++;
                }
            }

            await _dbContext.SaveChangesAsync();
            return Ok(new { success = true, message = $"Successfully updated {updatedCount} products in stock!", updatedCount });
        }

        [HttpGet("store-location")]
        public async Task<IActionResult> GetMyStoreLocation(CancellationToken ct)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var seller = await _dbContext.Sellers.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
            if (seller == null)
                return NotFound(new { success = false, message = "Seller profile not found." });

            return Ok(new
            {
                success = true,
                data = new
                {
                    seller.Id,
                    seller.StoreName,
                    seller.Address,
                    seller.PinCode,
                    seller.City,
                    seller.Latitude,
                    seller.Longitude,
                    seller.DeliveryRadiusKm,
                    seller.RestrictToAllowedZones
                }
            });
        }

        [HttpPut("store-location")]
        public async Task<IActionResult> UpdateMyStoreLocation([FromBody] UpdateMyStoreLocationDto dto, CancellationToken ct)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var seller = await _dbContext.Sellers.FirstOrDefaultAsync(s => s.UserId == userId, ct);
            if (seller == null)
                return NotFound(new { success = false, message = "Seller profile not found." });

            if (!string.IsNullOrWhiteSpace(dto.Address)) seller.Address = dto.Address.Trim();
            if (dto.PinCode != null) seller.PinCode = dto.PinCode.Trim();
            if (dto.City != null) seller.City = dto.City.Trim();
            if (dto.Latitude.HasValue) seller.Latitude = dto.Latitude;
            if (dto.Longitude.HasValue) seller.Longitude = dto.Longitude;
            if (dto.DeliveryRadiusKm.HasValue && dto.DeliveryRadiusKm.Value >= 0) seller.DeliveryRadiusKm = dto.DeliveryRadiusKm;

            await _dbContext.SaveChangesAsync(ct);
            return Ok(new { success = true, message = "Store location updated successfully." });
        }
    }

    public class UpdateMyStoreLocationDto
    {
        public string? Address { get; set; }
        public string? PinCode { get; set; }
        public string? City { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public decimal? DeliveryRadiusKm { get; set; }
    }

    public class BulkStockItemDto
    {
        public string? Barcode { get; set; }
        public string? ProductName { get; set; }
        public int? StockQuantity { get; set; }
        public decimal? Price { get; set; }
        public decimal? DiscountPrice { get; set; }
    }

    public class RestockProductDto
    {
        public int? AddStockQuantity { get; set; }
        public int? SetStockQuantity { get; set; }
        public decimal? Price { get; set; }
        public decimal? DiscountPrice { get; set; }
        public string? BatchNumber { get; set; }
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
    }
}
