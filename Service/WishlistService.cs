using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using ProductListItemDto = GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public class WishlistService : IWishlistService
    {
        private readonly ApplicationDbContext _context;

        public WishlistService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<ProductListItemDto>> GetWishlistAsync(string userId)
        {
            var wishlists = await _context.Wishlists
                .Where(w => w.UserId == userId)
                .Include(w => w.Product)
                .ThenInclude(p => p.Category)
                .Include(w => w.Product)
                .ThenInclude(p => p.Brand)
                .OrderByDescending(w => w.CreatedAt)
                .ToListAsync();

            return wishlists.Select(w => new ProductListItemDto
            {
                Id = w.Product.Id,
                Name = w.Product.Name,
                Price = w.Product.Price,
                DiscountPrice = w.Product.DiscountPrice > 0 ? w.Product.DiscountPrice : w.Product.Price,
                ImageUrl = w.Product.ImageUrl,
                UnitSize = w.Product.UnitSize ?? "1 Unit",
                BrandName = w.Product.Brand?.Name ?? string.Empty,
                CategoryName = w.Product.Category?.Name ?? string.Empty,
            }).ToList();
        }

        public async Task<bool> ToggleWishlistAsync(string userId, int productId)
        {
            var existing = await _context.Wishlists
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);

            if (existing != null)
            {
                _context.Wishlists.Remove(existing);
                await _context.SaveChangesAsync();
                return false; // Removed
            }
            else
            {
                var newWishlist = new Wishlist
                {
                    UserId = userId,
                    ProductId = productId,
                    CreatedAt = DateTime.UtcNow
                };
                await _context.Wishlists.AddAsync(newWishlist);
                await _context.SaveChangesAsync();
                return true; // Added
            }
        }

        public async Task RemoveFromWishlistAsync(string userId, int productId)
        {
            var existing = await _context.Wishlists
                .FirstOrDefaultAsync(w => w.UserId == userId && w.ProductId == productId);

            if (existing != null)
            {
                _context.Wishlists.Remove(existing);
                await _context.SaveChangesAsync();
            }
        }
    }
}

