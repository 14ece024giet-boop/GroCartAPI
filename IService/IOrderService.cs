using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface IOrderService
    {
        Task<Order> CreateOrderAsync(string userId, List<OrderItemRequest> items);
        Task<Order> GetOrderByIdAsync(int orderId);
        Task<IEnumerable<Order>> GetUserOrdersAsync(string userId);

        Task<Order> PlaceOrderFromBasketAsync(PlaceOrderRequest request);
        Task UpdateOrderStatusAsync(int orderId, OrderStatus newStatus);
        Task<OrderResponseDto> PlaceOrderAsync(CreateOrderRequestDto request, string userId);
    }
}
