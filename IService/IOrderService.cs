using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Mvc;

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
        Task<Order> MarkOrderAsShippedAsync(int orderId);
        Task<Order> GenerateOtpForOrderAsync(int orderId);
        Task<bool> VerifyOtp(int orderId, string otp);
        Task<bool> ResendOtp(int orderId);
        Task<string> UploadImageAsync(IFormFile file, string fileName );
        Task<Order> UpdateOrderAsync(Order order);
        Task<PaginatedOrdersDto> GetMyOrdersAsync(string userId, string? status, int page, int pageSize);
        Task RestoreStockForOrderAsync(Order order, CancellationToken ct = default);

    }
}
