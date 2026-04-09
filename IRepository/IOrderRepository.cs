using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IRepository
{
    public interface IOrderRepository
    {
        Task AddOrderAsync(Order order);
        Task<Order> GetOrderByIdAsync(int orderId);
        Task<IEnumerable<Order>> GetOrdersByUserIdAsync(string userId);
        Task<Order> GetOrderDetailsWithDeliveryAsync(int orderId);
        Task<Order> UpdateOrderAsync(Order order);
        //Task<Order> ResendOrderOtpAsync(int orderId);
        //Task<bool> VerifyOtpAsync(int orderId, string otpCode);
        Task SaveChangesAsync();
       
    }
}
