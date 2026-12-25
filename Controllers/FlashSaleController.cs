using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using GroCartAPI.Database;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProductListItemDto = GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class FlashSaleController : ControllerBase
    {
        private readonly ApplicationDbContext _context;

        public FlashSaleController(ApplicationDbContext context)
        {
            _context = context;
        }

        // ==========================================
        // 1. PUBLIC: GET ACTIVE FLASH SALE
        // ==========================================
        // GET: api/FlashSale
        [HttpGet]
        public async Task<IActionResult> GetActiveFlashSale()
        {
            var now = DateTime.UtcNow;

            // Fetch the currently live flash sale (within StartTime..EndTime and IsActive)
            var flashSale = await _context.FlashSales
                .Where(f => f.IsActive && f.StartTime <= now && f.EndTime > now)
                .OrderByDescending(f => f.CreatedAt)
                .FirstOrDefaultAsync();

            if (flashSale == null)
            {
                bool hasAnyConfigured = await _context.FlashSales.AnyAsync();
                if (hasAnyConfigured)
                {
                    // Admin explicitly paused/ended all campaigns -> hide Flash Sale card
                    return Ok(new ApiResponse<object>(true, "No active flash sale", new
                    {
                        flashSale = (object?)null,
                        items = new List<ProductListItemDto>()
                    }));
                }

                // Fresh install fallback before Admin creates their first campaign
                flashSale = new FlashSale
                {
                    Title = "Super Saver Deals",
                    BadgeText = "⚡ FLASH SALE",
                    StartTime = now,
                    EndTime = now.AddHours(4),
                    ClaimedPercentage = 85,
                    MinDiscountPercent = 15.00m,
                    MaxItems = 10,
                    IsActive = true
                };
            }

            var resultItems = new List<ProductListItemDto>();
            var includedProductIds = new HashSet<int>();

            // A. Fetch Explicitly Assigned Flash Sale Products (exclude exhausted allocations)
            var explicitItems = await _context.FlashSaleProducts
                .Where(fsp => fsp.FlashSaleId == flashSale.Id && (fsp.AllocatedQuantity <= 0 || fsp.SoldQuantity < fsp.AllocatedQuantity))
                .Include(fsp => fsp.Product)
                    .ThenInclude(p => p!.Brand)
                .Include(fsp => fsp.Product)
                    .ThenInclude(p => p!.Category)
                .ToListAsync();

            foreach (var fsp in explicitItems)
            {
                if (fsp.Product != null && fsp.Product.StockQuantity > 0)
                {
                    decimal finalDiscountPrice = fsp.DealPrice ?? (fsp.Product.DiscountPrice > 0 ? fsp.Product.DiscountPrice : fsp.Product.Price * 0.8m);

                    resultItems.Add(new ProductListItemDto
                    {
                        Id = fsp.Product.Id,
                        Name = fsp.Product.Name,
                        ImageUrl = fsp.Product.ImageUrl ?? "",
                        Price = fsp.Product.Price,
                        DiscountPrice = finalDiscountPrice,
                        BrandName = fsp.Product.Brand?.Name ?? "",
                        UnitSize = fsp.Product.UnitSize ?? "",
                        CategoryName = fsp.Product.Category?.Name ?? "",
                        StockQuantity = fsp.Product.StockQuantity
                    });

                    includedProductIds.Add(fsp.ProductId);
                }
            }

            // B. Dynamic Qualification Criteria Backfill
            int maxItems = flashSale.MaxItems > 0 ? flashSale.MaxItems : 10;
            int remainingSlots = maxItems - resultItems.Count;

            if (remainingSlots > 0)
            {
                decimal minDiscountRatio = (flashSale.MinDiscountPercent > 0 ? flashSale.MinDiscountPercent : 15.00m) / 100.0m;

                // Qualification criteria:
                // 1. StockQuantity > 5 (Available stock)
                // 2. Price > 0
                // 3. (Price - DiscountPrice) / Price >= minDiscountRatio (e.g. at least 15% discount)
                // 4. Not already included
                var dynamicProducts = await _context.Products
                    .Include(p => p.Brand)
                    .Include(p => p.Category)
                    .Where(p => !includedProductIds.Contains(p.Id) &&
                                p.StockQuantity > 5 &&
                                p.Price > 0 &&
                                p.DiscountPrice > 0 &&
                                p.DiscountPrice < p.Price &&
                                ((p.Price - p.DiscountPrice) / p.Price) >= minDiscountRatio)
                    .OrderByDescending(p => (p.Price - p.DiscountPrice) / p.Price)
                    .Take(remainingSlots)
                    .Select(p => new ProductListItemDto
                    {
                        Id = p.Id,
                        Name = p.Name,
                        ImageUrl = p.ImageUrl ?? "",
                        Price = p.Price,
                        DiscountPrice = p.DiscountPrice,
                        BrandName = p.Brand != null ? p.Brand.Name : "",
                        UnitSize = p.UnitSize ?? "",
                        CategoryName = p.Category != null ? p.Category.Name : "",
                        StockQuantity = p.StockQuantity
                    })
                    .ToListAsync();

                resultItems.AddRange(dynamicProducts);
            }

            // C. Fallback: If still need items, include top best sellers or discounted items
            if (resultItems.Count < maxItems)
            {
                int needed = maxItems - resultItems.Count;
                var existingIds = resultItems.Select(x => x.Id).ToHashSet();

                var fallbackProducts = await _context.Products
                    .Include(p => p.Brand)
                    .Include(p => p.Category)
                    .Where(p => !existingIds.Contains(p.Id) && p.StockQuantity > 0 && (p.IsBestSelling || p.DiscountPrice < p.Price))
                    .Take(needed)
                    .Select(p => new ProductListItemDto
                    {
                        Id = p.Id,
                        Name = p.Name,
                        ImageUrl = p.ImageUrl ?? "",
                        Price = p.Price,
                        DiscountPrice = p.DiscountPrice > 0 ? p.DiscountPrice : p.Price * 0.85m,
                        BrandName = p.Brand != null ? p.Brand.Name : "",
                        UnitSize = p.UnitSize ?? "",
                        CategoryName = p.Category != null ? p.Category.Name : "",
                        StockQuantity = p.StockQuantity
                    })
                    .ToListAsync();

                resultItems.AddRange(fallbackProducts);
            }

            return Ok(new ApiResponse<object>(true, "Active flash sale fetched successfully", new
            {
                flashSale = new
                {
                    flashSale.Id,
                    flashSale.Title,
                    flashSale.BadgeText,
                    flashSale.StartTime,
                    flashSale.EndTime,
                    flashSale.ClaimedPercentage,
                    flashSale.MinDiscountPercent,
                    flashSale.MaxItems,
                    flashSale.IsActive
                },
                items = resultItems
            }));
        }

        // ==========================================
        // 2. ADMIN: GET ALL FLASH SALE CAMPAIGNS
        // ==========================================
        // GET: api/FlashSale/all
        [HttpGet("all")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetAllFlashSales()
        {
            var campaigns = await _context.FlashSales
                .Include(f => f.FlashSaleProducts)
                    .ThenInclude(fp => fp.Product)
                .OrderByDescending(f => f.CreatedAt)
                .Select(f => new
                {
                    f.Id,
                    f.Title,
                    f.BadgeText,
                    f.StartTime,
                    f.EndTime,
                    f.ClaimedPercentage,
                    f.MinDiscountPercent,
                    f.MaxItems,
                    f.IsActive,
                    ProductCount = f.FlashSaleProducts.Count,
                    f.CreatedAt,
                    Products = f.FlashSaleProducts.Select(fp => new
                    {
                        fp.Id,
                        fp.ProductId,
                        ProductName = fp.Product != null ? fp.Product.Name : "Product",
                        NormalPrice = fp.Product != null ? (fp.Product.DiscountPrice > 0 ? fp.Product.DiscountPrice : fp.Product.Price) : 0m,
                        fp.DealPrice,
                        fp.AllocatedQuantity,
                        fp.SoldQuantity,
                        fp.MaxPerUser
                    }).ToList()
                })
                .ToListAsync();

            return Ok(new ApiResponse<object>(true, "All flash sales fetched successfully", campaigns));
        }

        // ==========================================
        // 3. ADMIN: CREATE FLASH SALE CAMPAIGN
        // ==========================================
        // POST: api/FlashSale
        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateFlashSale([FromBody] FlashSale flashSale)
        {
            if (flashSale == null) return BadRequest("Invalid flash sale data");

            flashSale.CreatedAt = DateTime.UtcNow;
            if (flashSale.StartTime == default) flashSale.StartTime = DateTime.UtcNow;
            if (flashSale.EndTime == default) flashSale.EndTime = DateTime.UtcNow.AddHours(6);

            _context.FlashSales.Add(flashSale);
            await _context.SaveChangesAsync();

            return Ok(new ApiResponse<FlashSale>(true, "Flash sale created successfully", flashSale));
        }

        // ==========================================
        // 4. ADMIN: UPDATE FLASH SALE CAMPAIGN
        // ==========================================
        // PUT: api/FlashSale/{id}
        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateFlashSale(int id, [FromBody] FlashSale updated)
        {
            var existing = await _context.FlashSales.FindAsync(id);
            if (existing == null) return NotFound("Flash sale campaign not found");

            existing.Title = updated.Title ?? existing.Title;
            existing.BadgeText = updated.BadgeText ?? existing.BadgeText;
            existing.StartTime = updated.StartTime != default ? updated.StartTime : existing.StartTime;
            existing.EndTime = updated.EndTime != default ? updated.EndTime : existing.EndTime;
            existing.ClaimedPercentage = updated.ClaimedPercentage > 0 ? updated.ClaimedPercentage : existing.ClaimedPercentage;
            existing.MinDiscountPercent = updated.MinDiscountPercent > 0 ? updated.MinDiscountPercent : existing.MinDiscountPercent;
            existing.MaxItems = updated.MaxItems > 0 ? updated.MaxItems : existing.MaxItems;
            existing.IsActive = updated.IsActive;

            await _context.SaveChangesAsync();
            return Ok(new ApiResponse<FlashSale>(true, "Flash sale updated successfully", existing));
        }

        // ==========================================
        // 5. ADMIN: TOGGLE CAMPAIGN ACTIVE STATUS
        // ==========================================
        // POST: api/FlashSale/{id}/toggle
        [HttpPost("{id}/toggle")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> ToggleFlashSale(int id)
        {
            var existing = await _context.FlashSales.FindAsync(id);
            if (existing == null) return NotFound("Flash sale campaign not found");

            existing.IsActive = !existing.IsActive;
            await _context.SaveChangesAsync();

            return Ok(new ApiResponse<object>(true, $"Flash sale {(existing.IsActive ? "activated" : "deactivated")} successfully", new
            {
                existing.Id,
                existing.Title,
                existing.IsActive
            }));
        }

        // ==========================================
        // 6. ADMIN: ASSIGN PRODUCT TO FLASH SALE
        // ==========================================
        // POST: api/FlashSale/{id}/products
        [HttpPost("{id}/products")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AddProductToFlashSale(int id, [FromBody] AddFlashSaleProductDto request)
        {
            var flashSale = await _context.FlashSales.FindAsync(id);
            if (flashSale == null) return NotFound("Flash sale not found");

            var product = await _context.Products.FindAsync(request.ProductId);
            if (product == null) return NotFound("Product not found");

            var existingMapping = await _context.FlashSaleProducts
                .FirstOrDefaultAsync(f => f.FlashSaleId == id && f.ProductId == request.ProductId);

            if (existingMapping != null)
            {
                existingMapping.DealPrice = request.DealPrice;
                existingMapping.AllocatedQuantity = request.AllocatedQuantity > 0 ? request.AllocatedQuantity : existingMapping.AllocatedQuantity;
                existingMapping.MaxPerUser = request.MaxPerUser > 0 ? request.MaxPerUser : existingMapping.MaxPerUser;
            }
            else
            {
                var mapping = new FlashSaleProduct
                {
                    FlashSaleId = id,
                    ProductId = request.ProductId,
                    DealPrice = request.DealPrice,
                    AllocatedQuantity = request.AllocatedQuantity > 0 ? request.AllocatedQuantity : 50,
                    MaxPerUser = request.MaxPerUser > 0 ? request.MaxPerUser : 1,
                    CreatedAt = DateTime.UtcNow
                };
                _context.FlashSaleProducts.Add(mapping);
            }

            await _context.SaveChangesAsync();
            return Ok(new ApiResponse<string>(true, "Product assigned to flash sale successfully", $"Product {product.Name} added to {flashSale.Title}"));
        }

        // ==========================================
        // 7. ADMIN: REMOVE PRODUCT FROM FLASH SALE
        // ==========================================
        // DELETE: api/FlashSale/{id}/products/{productId}
        [HttpDelete("{id}/products/{productId}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> RemoveProductFromFlashSale(int id, int productId)
        {
            var mapping = await _context.FlashSaleProducts
                .FirstOrDefaultAsync(f => f.FlashSaleId == id && f.ProductId == productId);

            if (mapping == null) return NotFound("Product is not assigned to this flash sale");

            _context.FlashSaleProducts.Remove(mapping);
            await _context.SaveChangesAsync();

            return Ok(new ApiResponse<bool>(true, "Product removed from flash sale", true));
        }

        // ==========================================
        // 8. ADMIN: DELETE FLASH SALE CAMPAIGN
        // ==========================================
        // DELETE: api/FlashSale/{id}
        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteFlashSale(int id)
        {
            var flashSale = await _context.FlashSales.FindAsync(id);
            if (flashSale == null) return NotFound("Flash sale not found");

            _context.FlashSales.Remove(flashSale);
            await _context.SaveChangesAsync();

            return Ok(new ApiResponse<bool>(true, "Flash sale deleted successfully", true));
        }
    }

    public class AddFlashSaleProductDto
    {
        public int ProductId { get; set; }
        public decimal? DealPrice { get; set; }
        public int AllocatedQuantity { get; set; } = 50;
        public int MaxPerUser { get; set; } = 1;
    }
}
