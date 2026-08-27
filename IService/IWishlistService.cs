using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;

namespace GroCartAPI.IService
{
    public interface IWishlistService
    {
        Task<List<ProductListItemDto>> GetWishlistAsync(string userId);
        Task<bool> ToggleWishlistAsync(string userId, int productId);
        Task RemoveFromWishlistAsync(string userId, int productId);
    }
}

