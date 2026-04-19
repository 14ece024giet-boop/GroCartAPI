using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IRepository
{
    public interface IBasketRepository
    {
        Task<Basket> GetBasketByUserIdAsync(string userId);
        Task AddOrUpdateBasketItemAsync(string userId, int productId, int quantity);
        Task RemoveBasketItemAsync(string userId, int productId);
        Task ClearBasketAsync(string userId);
        Task SaveChangesAsync();
    }
}
