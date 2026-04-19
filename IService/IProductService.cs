


using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;

namespace GroCartAPI.IService
{
    public interface IProductService
    {
        Task<List<ProductListItemDto>> GetProductsAsync(ProductQuery query );

        Task<ProductCreateDto> CreateProductAsync(ProductCreateDto dto, string userId);

        Task<bool> DeleteProductAsync(int id);
    }
}