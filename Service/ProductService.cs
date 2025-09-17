using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class ProductService : IProductService
    {
        private readonly IProductRepository _productRepository;
        ILogger<ProductService> _logger;

        public ProductService(IProductRepository productRepository , ILogger<ProductService> logger)
        {
            _productRepository = productRepository;
            _logger = logger;
        }

        public async Task<HomeScreenResponseDto> GetHomeScreenDataAsync()
        {
            var response = new HomeScreenResponseDto();

            try
            {
                response.BestSellingItems = await GetBestSellingProducts();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load Best Selling Items");
                response.BestSellingItems = Enumerable.Empty<ProductListItemDto>();
            }

            try
            {
                response.ExclusiveItems = await GetExclusiveProducts();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load Exclusive Items");
                response.ExclusiveItems = Enumerable.Empty<ProductListItemDto>();
            }

            // Add more try-catch for other sections if needed

            return response;
        }

        private async Task<IEnumerable<ProductListItemDto>> GetBestSellingProducts()
        {
           return   await _productRepository.GetBestSellingProductsAsync();
        }
        private async Task<IEnumerable<ProductListItemDto>> GetExclusiveProducts()
        {
            return await _productRepository.GetExclusiveProductsAsync();
        }

        public async Task<IEnumerable<ProductResponseDto>> GetAllProductsAsync()
        {
            var products = await _productRepository.GetAllProductsAsync();
           return products.Select(p => new ProductResponseDto
            {
                Id = p.Id,
                Title = p.Title,
                ImageUrl = p.ImageUrl,
                Price = p.Price,
                DiscountPrice = p.DiscountPrice,
                UnitSize = p.UnitSize,
                Description = p.Description,
                CreatedAt = p.CreatedAt,
                BrandName = p.Brand?.Name,
                CategoryName = p.Category?.Name
           });
        }

        public async Task<ProductDetailsDTO> GetProductByIdAsync(int productId)
        {
            var product = await _productRepository.GetProductByIdAsync(productId);
            return new ProductDetailsDTO()
            {
                Id = product.Id,
                Title = product.Title,
                ImageUrl = product.ImageUrl,
                Price = product.Price,
                DiscountPrice = product.DiscountPrice,
                UnitSize = product.UnitSize,
                Description = product.Description,
                BrandName = product.Brand.Name,
                CategoryName = product.Category.Name,
                IsBestSelling = product.IsBestSelling,
                IsExclusive = product.IsExclusive
            };
        }


        public async Task<ProductCreateDto> CreateProductAsync(ProductCreateDto dto)
        {
            var newProduct = new Product()
            {
                Title = dto.Title,
                ImageUrl = dto.ImageUrl,
                CategoryId = dto.CategoryId,
                BrandId = dto.BrandId,
                Price = dto.Price,
                DiscountPrice = dto.DiscountPrice,
                UnitSize = dto.UnitSize,
                Description = dto.Description,
                CreatedAt = DateTime.UtcNow
            };
            await _productRepository.AddProductAsync(newProduct);
            await _productRepository.SaveChangesAsync();
            return dto;
        }

        public async Task<Product> UpdateProductAsync(Product product)
        {
            var existingProduct = await _productRepository.GetProductByIdAsync(product.Id);
            if (existingProduct == null)
                return null;

            existingProduct.Title = product.Title;
            existingProduct.ImageUrl = product.ImageUrl;
            existingProduct.CategoryId = product.CategoryId;
            existingProduct.BrandId = product.BrandId;
            existingProduct.Price = product.Price;
            existingProduct.DiscountPrice = product.DiscountPrice;
            existingProduct.UnitSize = product.UnitSize;
            existingProduct.Description = product.Description;

            _productRepository.UpdateProduct(existingProduct);
            await _productRepository.SaveChangesAsync();
            return existingProduct;
        }

        public async Task<bool> DeleteProductAsync(int productId)
        {
            var product = await _productRepository.GetProductByIdAsync(productId);
            if (product == null)
                return false;

            _productRepository.DeleteProduct(product);
            await _productRepository.SaveChangesAsync();
            return true;
        }

        public async Task<List<ProductListItemDto>> GetProductsByIdsAsync(List<int> ids)
        {
            return await _productRepository.GetProductsByIdsAsync(ids);
        }
        public async Task<IEnumerable<ProductListItemDto>> GetBestSellingProductsAsync()
        {
           return await GetBestSellingProducts();
        }


        public async  Task<IEnumerable<ProductListItemDto>> GetExclusiveProductsAsync()
        {
            return await GetExclusiveProducts();
           
        }
    }
}
