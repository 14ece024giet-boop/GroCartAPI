using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GroCartAPI.Repository
{
    public class ProductRepository : IProductRepository
    {
        private readonly ApplicationDbContext _dbContext;

        public ProductRepository(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<IEnumerable<Product>> GetAllProductsAsync()
        {
            return await _dbContext.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .ToListAsync();
        }

        public async Task<Product> GetProductByIdAsync(int productId)
        {
            return await _dbContext.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .FirstOrDefaultAsync(p => p.Id == productId);
        }

        public async Task AddProductAsync(Product product)
        {
            await _dbContext.Products.AddAsync(product);
        }

        public void UpdateProduct(Product product)
        {
            _dbContext.Products.Update(product);
        }

        public void DeleteProduct(Product product)
        {
            _dbContext.Products.Remove(product);
        }

        public async Task<IEnumerable<ProductListItemDto>> GetBestSellingProductsAsync()
        {
            // Example query to get products marked as best selling
            return await _dbContext.Products
                .Where(p => p.IsBestSelling)
                .Select(p => new ProductListItemDto
                {
                    Id = p.Id,
                    Title = p.Title,
                    ImageUrl = p.ImageUrl,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    Quantity = 1, // default or from product data
                    ProductFeature = "Best Selling Product",
                    UnitSize = p.UnitSize,
                }).ToListAsync();
        }


        public async Task<IEnumerable<ProductListItemDto>> GetExclusiveProductsAsync()
        {
            // Example query for exclusive products
            return await _dbContext.Products
                .Where(p => p.IsExclusive)
                .Select(p => new ProductListItemDto
                {
                    Id = p.Id,
                    Title = p.Title,
                    ImageUrl = p.ImageUrl,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    Quantity = 1,
                    ProductFeature = "Exclusive Product",
                    UnitSize = p.UnitSize,
                }).ToListAsync();
        }

        public async Task<List<ProductListItemDto>> GetProductsByIdsAsync(List<int> ids)
        {
            return await _dbContext.Products
                .Include(p => p.Category)
                .Include(p => p.Brand)
                .Where(p => ids.Contains(p.Id))
                .Select(p => new ProductListItemDto
                {
                    Id = p.Id,
                    Title = p.Title,
                    ImageUrl = p.ImageUrl,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    UnitSize = p.UnitSize,
                })
                .ToListAsync();
        }

        public async Task<decimal> GetDiscountAmountAsync(string couponCode, decimal currentSubtotal)
        {
            if (string.IsNullOrEmpty(couponCode))
                return 0m;

            // Example logic: lookup coupon, check if valid, compute discount
            var coupon = await _dbContext.Coupons
                .FirstOrDefaultAsync(c => c.Code == couponCode && c.IsActive);

            if (coupon == null)
                return 0m;

            // Suppose coupon has property DiscountPercentage
            return currentSubtotal * (coupon.DiscountPercentage / 100m);
        }

        public Task<decimal> GetDeliveryFeeAsync(string deliveryType)
        {
            // Example: flat fee logic
            decimal fee = 0m;
            if (deliveryType?.ToLower() == "delivery")
            {
                fee = 5m; // flat rate, or computed by distance, etc
            }
            return Task.FromResult(fee);
        }
        public async Task SaveChangesAsync()
        {
            await _dbContext.SaveChangesAsync();
        }
    }
}
