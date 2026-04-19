using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using GroCartAPI.Repository;
using Microsoft.EntityFrameworkCore;
using ProductCreateDto = GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product.ProductCreateDto;

namespace GroCartAPI.Service
{
    public class ProductService : IProductService
    {
        private readonly IGenericRepository<Product> _productRepository;
        private readonly IGenericRepository<Seller> _sellerRepository;

        public ProductService(
     IGenericRepository<Product> productRepository,
     IGenericRepository<Seller> sellerRepository)
        {
            _productRepository = productRepository;
            _sellerRepository = sellerRepository;
        }

        public async Task<List<Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto>> GetProductsAsync(ProductQuery query)
        {
            return await _productRepository.GetAsync(
                filter: p =>
                    (!query.IsBestSelling.HasValue || p.IsBestSelling == query.IsBestSelling) &&
                    (!query.IsExclusive.HasValue || p.IsExclusive == query.IsExclusive) &&
                    (query.Ids == null || query.Ids.Count == 0 || query.Ids.Contains(p.Id)),

                selector: p => new Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    ImageUrl = p.ImageUrl,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    BrandName = p.Brand!.Name
                },

                include: q => q.Include(p => p.Brand)
            );
        }

        public async Task<ProductCreateDto> CreateProductAsync(ProductCreateDto dto, string userId)
        {
            // 🔹 Get seller by userId
            var sellers = await _sellerRepository.GetAsync(
                s => s.UserId == userId,
                s => s
            );

            var seller = sellers.FirstOrDefault();
            // ❌ Not a seller
            if (seller == null)
                throw new Exception("User is not a seller.");

            // ❌ Not approved
            if (!seller.IsApproved)
                throw new Exception("Seller is not approved yet.");
            var product = new Product
            {
                Name = dto.Title,
                ImageUrl = dto.ImageUrl,
                CategoryId = dto.CategoryId,
                BrandId = dto.BrandId,
                SellerId = seller.Id,
                Price = dto.Price,
                DiscountPrice = dto.DiscountPrice,
                UnitSize = dto.UnitSize,
                Description = dto.Description,
                IsBestSelling = dto.IsBestSelling,
                IsExclusive = dto.IsExclusive,
                CreatedAt = DateTime.UtcNow
            };

            await _productRepository.AddAsync(product);
            return dto;
        }

        public async Task<bool> DeleteProductAsync(int id)
        {
            var product = await _productRepository.GetByIdAsync(id);
            if (product == null) return false;

            _productRepository.Delete(product);
            return true;
        }

    
    }
}