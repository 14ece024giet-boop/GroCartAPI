using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface IBasketService
    {
        Task<Basket> GetBasketAsync(string userId);
        Task AddOrUpdateItemAsync(string userId, int productId, int quantity);
        Task RemoveItemAsync(string userId, int productId);
        Task ClearBasketAsync(string userId);
    }
}
