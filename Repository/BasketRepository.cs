using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;
using System;

namespace GroCartAPI.Repository
{
    public class BasketRepository : IBasketRepository
    {
        private readonly ApplicationDbContext _context;

        public BasketRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Basket> GetBasketByUserIdAsync(string userId)
        {
            return await _context.Baskets
                .Include(b => b.BasketItems)
                .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(b => b.UserId == userId);
        }

        public async Task AddOrUpdateBasketItemAsync(string userId, int productId, int quantity)
        {
            var basket = await GetBasketByUserIdAsync(userId);

            if (basket == null)
            {
                basket = new Basket { UserId = userId };
                _context.Baskets.Add(basket);
            }

            var basketItem = basket.BasketItems.FirstOrDefault(i => i.ProductId == productId);

            if (basketItem == null)
            {
                if (quantity > 0)
                {
                    basketItem = new BasketItem
                    {
                        ProductId = productId,
                        Quantity = quantity,
                        Basket = basket
                    };
                    basket.BasketItems.Add(basketItem);
                }
            }
            else
            {
                if (quantity <= 0)
                {
                    _context.BasketItems.Remove(basketItem);
                }
                else
                {
                    basketItem.Quantity = quantity;
                }
            }

            await SaveChangesAsync();
        }
        public async Task RemoveBasketItemAsync(string userId, int productId)
        {
            var basket = await GetBasketByUserIdAsync(userId);
            if (basket == null) return;

            var basketItem = basket.BasketItems.FirstOrDefault(i => i.ProductId == productId);
            if (basketItem != null)
            {
                _context.BasketItems.Remove(basketItem);
                await SaveChangesAsync();
            }
        }
        public async Task ClearBasketAsync(string userId)
        {
            var basket = await GetBasketByUserIdAsync(userId);
            if (basket != null)
            {
                _context.BasketItems.RemoveRange(basket.BasketItems);
                await SaveChangesAsync();
            }
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }

    }
}
