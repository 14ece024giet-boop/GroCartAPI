using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IRepository
{
    public interface IProductRepository
    {

        Task<IEnumerable<ProductListItemDto>> GetBestSellingProductsAsync();
        Task<IEnumerable<ProductListItemDto>> GetExclusiveProductsAsync();
        Task<IEnumerable<Product>> GetAllProductsAsync();
        Task<Product> GetProductByIdAsync(int productId);
        Task AddProductAsync(Product product);
        void UpdateProduct(Product product);
        void DeleteProduct(Product product);
        

        Task SaveChangesAsync();
    }
}
