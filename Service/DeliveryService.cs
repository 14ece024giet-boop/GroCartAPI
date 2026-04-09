using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class DeliveryService : IDeliveryService
    {
        private readonly IOrderRepository _orderRepository;

        public DeliveryService(IOrderRepository orderRepository)
        {
            _orderRepository = orderRepository;
        }

        public async Task<DeliveryOrderDetailsDto> GetDeliveryOrderDetailsAsync(int orderId)
        {
            var order = await _orderRepository.GetOrderDetailsWithDeliveryAsync(orderId);

            if (order == null)
                return null;

            var dto = new DeliveryOrderDetailsDto
            {
                OrderId = order.Id,
                OrderDate = order.OrderDate,
                OrderStatus = order.Status.ToString(),
                Recipient = new RecipientDto
                {
                    Name = order.UserAddress.User.Name,
                    ContactNumber = order.UserAddress.User.PhoneNumber 
                },
                DeliveryAddress = new DeliveryAddressDto
                {
                    AddressLine1 = order?.UserAddress?.DeliveryPointAddress.Name ?? "N/A",
                    RoomNumber = order.UserAddress?.RoomNumber,
                   
                },
                Items = order.OrderItems.Select(item => new ItemDto
                {
                    ProductId = item.ProductId.ToString(),
                    Name = item.Product.Name,
                    Quantity = item.Quantity
                }).ToList(),
                Payment = new PaymentDto
                {
                    DeliveryType = order.DeliveryType,
                    AmountToCollect = order.DeliveryType == "COD" ? order.TotalAmount : 0
                },
                QrCodeData = $"https://yourdomain.com/qr/{order.Id}"
            };

            return dto;
        }

    }
}
