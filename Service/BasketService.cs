using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class BasketService : IBasketService
    {
        private readonly IBasketRepository _basketRepository;

        public BasketService(IBasketRepository basketRepository)
        {
            _basketRepository = basketRepository;
        }

        public async Task<Basket> GetBasketAsync(string userId)
        {
            return await _basketRepository.GetBasketByUserIdAsync(userId);
        }

        public async Task AddOrUpdateItemAsync(string userId, int productId, int quantity)
        {
            await _basketRepository.AddOrUpdateBasketItemAsync(userId, productId, quantity);
        }
        public async Task RemoveItemAsync(string userId, int productId)
        {
            await _basketRepository.RemoveBasketItemAsync(userId, productId);
        }

        public async Task ClearBasketAsync(string userId)
        {
            await _basketRepository.ClearBasketAsync(userId);
        }
    }
}
