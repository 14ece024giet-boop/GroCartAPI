using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;
        private readonly IBasketRepository _basketRepo;
        private readonly ICheckoutService _checkoutService;
        private readonly IUserAddressService _userAddressService;
        public OrderService(IOrderRepository orderRepository, IProductRepository productRepository , IBasketRepository basketRepo , ICheckoutService checkoutService , IUserAddressService userAddressService)
        {
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _basketRepo = basketRepo;
            _checkoutService = checkoutService;
            _userAddressService = userAddressService;
        }
        public async Task<Order> CreateOrderAsync(string userId, List<OrderItemRequest> items)
        {
            var order = new Order
            {
                UserId = userId,
                OrderDate = DateTime.UtcNow,
                OrderItems = new List<OrderItem>()
            };

            decimal totalAmount = 0;

            foreach (var item in items)
            {
                var product = await _productRepository.GetProductByIdAsync(item.ProductId);
                if (product == null)
                    throw new Exception($"Product with ID {item.ProductId} not found.");

                decimal price = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;
                totalAmount += price * item.Quantity;

                order.OrderItems.Add(new OrderItem
                {
                    ProductId = product.Id,
                    Quantity = item.Quantity,
                    UnitPrice = price
                });
            }

            order.TotalAmount = totalAmount;
            await _orderRepository.AddOrderAsync(order);
            await _orderRepository.SaveChangesAsync();

            return order;
        }

        public async Task<Order> GetOrderByIdAsync(int orderId)
        {
            return await _orderRepository.GetOrderByIdAsync(orderId);
        }

        public async Task<IEnumerable<Order>> GetUserOrdersAsync(string userId)
        {
            return await _orderRepository.GetOrdersByUserIdAsync(userId);
        }
        public async Task<Order> PlaceOrderFromBasketAsync(PlaceOrderRequest request)
        {
            var basket = await _basketRepo.GetBasketByUserIdAsync(request.UserId);
            if (basket == null || !basket.Items.Any())
                throw new Exception("Basket is empty.");

            var order = new Order
            {
                UserId = request.UserId,
                Status = Models.Constants.OrderStatus.Pending,
                OrderItems = new List<OrderItem>()
            };

            decimal total = 0;

            foreach (var item in basket.Items)
            {
                var product = await _productRepository.GetProductByIdAsync(item.ProductId);
                if (product == null) continue;

                order.OrderItems.Add(new OrderItem
                {
                    ProductId = product.Id,
                    Quantity = item.Quantity,
                    UnitPrice = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price
                });

                total += (product.DiscountPrice > 0 ? product.DiscountPrice : product.Price) * item.Quantity;
            }

            order.TotalAmount = total;

            await _orderRepository.AddOrderAsync(order);

            // Optionally: clear basket
            await _basketRepo.ClearBasketAsync(request.UserId);

            return order;
        }

        public async Task UpdateOrderStatusAsync(int orderId, OrderStatus newStatus)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);

            if (order == null)
                throw new Exception("Order not found");

            // Optional: validate allowed transitions (e.g., can't go from Delivered → Pending)
            if (!IsValidTransition(order.Status, newStatus))
                throw new InvalidOperationException($"Invalid status transition from {order.Status} to {newStatus}");

            order.Status = newStatus;
            await _orderRepository.SaveChangesAsync();
        }
        public async Task<OrderResponseDto> PlaceOrderAsync(CreateOrderRequestDto request, string userId)
        {
            var userAddress = await _userAddressService.GetAddressByIdAsync(userId);
            if (userAddress == null || userAddress.UserId != userId)
                throw new Exception("Invalid address");

            var summaryRequest = new CheckoutSummaryRequestDto
            {
                CartItems = request.Items.Select(x => new CartItemDto
                {
                    ProductId = x.ProductId,
                    Quantity = x.Quantity
                }).ToList(),
                CouponCode = request.CouponCode,
                DeliveryType = request.DeliveryType
            };

            var summary = await _checkoutService.CalculateSummaryAsync(summaryRequest);
            var products = await _productRepository.GetProductsByIdsAsync(request.Items.Select(i => i.ProductId).ToList());

            var orderItems = request.Items.Select(item =>
            {
                var product = products.First(p => p.Id == item.ProductId);
                var price = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;

                return new OrderItem
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = price
                };
            }).ToList();

            var order = new Order
            {
                UserId = userId,
                OrderDate = DateTime.UtcNow,
                TotalAmount = summary.GrandTotal,
                CouponCode = request.CouponCode,
                DeliveryType = request.DeliveryType,
                UserAddressId = request.UserAddressId,
                Status = OrderStatus.Pending,
                OrderItems = orderItems
            };

            await _orderRepository.AddOrderAsync(order);

            // QR Code generation
            var qrCodeUrl = GenerateOrderQRCode(order);

            return new OrderResponseDto
            {
                OrderId = order.Id,
                QRCodeUrl = qrCodeUrl
            };
            }

        private bool IsValidTransition(OrderStatus current, OrderStatus next)
        {
            return current switch
            {
                OrderStatus.Pending => next == OrderStatus.Paid || next == OrderStatus.Cancelled,
                OrderStatus.Paid => next == OrderStatus.Shipped || next == OrderStatus.Cancelled,
                OrderStatus.Shipped => next == OrderStatus.Delivered,
                OrderStatus.Delivered => false, // Cannot go forward
                OrderStatus.Cancelled => false, // Cannot go forward
                _ => false
            };
        }

        private string GenerateOrderQRCode(Order order)
        {
            // Generate QR code (e.g., using QRCoder or any other lib)
            // Return as base64 or URL
            return $"https://yourdomain.com/order/qr/{order.Id}";
        }
    }
}
