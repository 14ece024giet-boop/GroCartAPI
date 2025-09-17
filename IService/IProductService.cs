using GroCartAPI.IRepository;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface IProductService
    {
        Task<HomeScreenResponseDto> GetHomeScreenDataAsync();
        Task<ProductCreateDto> CreateProductAsync(ProductCreateDto product);
        Task<Product> UpdateProductAsync(Product product);
        Task<bool> DeleteProductAsync(int productId);
        Task<IEnumerable<ProductResponseDto>> GetAllProductsAsync();
        Task<ProductDetailsDTO> GetProductByIdAsync(int productId);
        Task<IEnumerable<ProductListItemDto>> GetBestSellingProductsAsync();
        Task<IEnumerable<ProductListItemDto>> GetExclusiveProductsAsync();
        Task<List<ProductListItemDto>> GetProductsByIdsAsync(List<int> ids);

    }
}
