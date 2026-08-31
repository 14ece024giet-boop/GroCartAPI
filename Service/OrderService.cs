using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Service
{
    public class OrderService : IOrderService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly IProductRepository _productRepository;
        private readonly IBasketRepository _basketRepo;
        private readonly ICheckoutService _checkoutService;
        private readonly IUserAddressService _userAddressService;
        private readonly IUserAddressRepository _userAddressRepo;
        private readonly Cloudinary _cloudinary;

        public OrderService(
            IOrderRepository orderRepository,
            IProductRepository productRepository,
            IBasketRepository basketRepo,
            ICheckoutService checkoutService,
            IUserAddressService userAddressService,
            IUserAddressRepository userAddressRepo,
            IConfiguration configuration
        )
        {
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _basketRepo = basketRepo;
            _checkoutService = checkoutService;
            _userAddressService = userAddressService;
            _userAddressRepo = userAddressRepo;

            var account = new Account(
               configuration["Cloudinary:CloudName"],
               configuration["Cloudinary:ApiKey"],
               configuration["Cloudinary:ApiSecret"]
            );

            _cloudinary = new Cloudinary(account);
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
            if (basket == null || !basket.BasketItems.Any())
                throw new Exception("Basket is empty.");

            var order = new Order
            {
                UserId = request.UserId,
                Status = Models.Constants.OrderStatus.StoreConfirmation,
                OrderItems = new List<OrderItem>()
            };

            decimal total = 0;

            foreach (var item in basket.BasketItems)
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
            // 1. Resolve or create user address
            var userAddress = await _userAddressRepo.GetByIdAsync(userId);
            int userAddressId;

            if (userAddress == null)
            {
                if (request.DeliveryPointId <= 0)
                    throw new InvalidOperationException("Please select a valid delivery point.");

                userAddressId = await _userAddressService.CreateAddressAsync(new CreateUserAddressDto
                {
                    DeliveryPointId = request.DeliveryPointId,
                    RoomNumber = request.RoomNumber ?? "",
                    RecipientName = request.RecipientName,
                    AdditionalInfo = request.AdditionalInfo
                }, userId);
            }
            else
            {
                if (request.DeliveryPointId > 0)
                {
                    userAddress.DeliveryPointId = request.DeliveryPointId;
                    if (!string.IsNullOrWhiteSpace(request.RoomNumber))
                    {
                        userAddress.RoomNumber = request.RoomNumber;
                    }
                    await _userAddressRepo.UpdateAsync(userAddress);
                }
                userAddressId = userAddress.Id;
            }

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
                var product = products.FirstOrDefault(p => p.Id == item.ProductId);
                if (product == null)
                    throw new InvalidOperationException($"Product with ID {item.ProductId} not found.");

                var price = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;

                return new OrderItem
                {
                    ProductId = item.ProductId,
                    Quantity = item.Quantity,
                    UnitPrice = price
                };
            }).ToList();

            var qrCodeToken = $"GROCART-{Guid.NewGuid().ToString("N").Substring(0, 10).ToUpper()}";

            var order = new Order
            {
                UserId = userId,
                OrderDate = DateTime.UtcNow,
                TotalAmount = summary.GrandTotal,
                Subtotal = summary.Subtotal,
                Discount = summary.Discount,
                DeliveryFee = summary.DeliveryFee,
                CouponCode = request.CouponCode,
                DeliveryType = request.DeliveryType,
                UserAddressId = userAddressId,
                Status = OrderStatus.StoreConfirmation,
                OrderItems = orderItems,
                OrderQRCode = qrCodeToken
            };

            await _orderRepository.AddOrderAsync(order);

            return new OrderResponseDto
            {
                QRCodeUrl = order.OrderQRCode
            };
        }
        public async Task<Order> GenerateOtpForOrderAsync(int orderId)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);
            if (order == null)
                throw new Exception("Order not found");

            if (order.Status != OrderStatus.OnTheWay)
                throw new InvalidOperationException("OTP can only be generated for orders out for delivery");

            order.OtpExpiresAt = DateTime.UtcNow.AddMinutes(10);
            order.OtpVerified = false;
            order.OtpAttempts = 0;

            var updatedOrder = await _orderRepository.UpdateOrderAsync(order);
           

            return updatedOrder;
        }
        private bool IsValidTransition(OrderStatus current, OrderStatus next)
        {
            return current switch
            {
                OrderStatus.StoreConfirmation => next == OrderStatus.Paid || next == OrderStatus.CanceledByStore,
                OrderStatus.Paid => next == OrderStatus.OnTheWay || next == OrderStatus.CanceledByStore,
                OrderStatus.OnTheWay => next == OrderStatus.OnTheWay,
             
            };
        }
   
        public async Task<Order> MarkOrderAsShippedAsync(int orderId)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);
            if (order == null)
                throw new Exception("Order not found");

            if (order.Status != OrderStatus.StoreConfirmation)
                throw new InvalidOperationException("Only confirmed orders can be marked as shipped");

            // ✅ Mark as shipped
            order.Status = OrderStatus.StoreConfirmation;

            // ✅ Generate OTP
            //order.OtpCode = GenerateOtp();
            order.OtpExpiresAt = DateTime.UtcNow.AddMinutes(10);
            order.OtpVerified = false;
            order.OtpAttempts = 0;

            var updateOrder = await _orderRepository.UpdateOrderAsync(order);

            return updateOrder;
            
        }

        public Task<bool> VerifyOtp(int orderId, string otp)
        {
            throw new NotImplementedException();
        }

        public Task<bool> ResendOtp(int orderId)
        {
            throw new NotImplementedException();
        }

        public async Task<string> UploadImageAsync(IFormFile file, string fileName)
        {
            await using var stream = file.OpenReadStream();

            var uploadParams = new ImageUploadParams
            {
                File = new FileDescription(fileName, stream),
                PublicId = $"orders/{fileName}",
                Overwrite = true,
                Folder = "orders"
            };

            var uploadResult = await _cloudinary.UploadAsync(uploadParams);
            return uploadResult.SecureUrl.ToString();
        }

        public async Task<Order> UpdateOrderAsync(Order order)
        {
          return await  _orderRepository.UpdateOrderAsync(order);
        }

        public async Task<PaginatedOrdersDto> GetMyOrdersAsync(string userId, string? status, int page, int pageSize)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 10;

            var (orders, totalCount) = await _orderRepository.GetMyOrdersFilteredAsync(userId, status, page, pageSize);

            var dtos = orders.Select(o =>
            {
                var items = o.OrderItems?.Select(oi => new MyOrderItemDto
                {
                    ProductId = oi.ProductId,
                    ProductName = oi.Product?.Name ?? "Grocery Item",
                    ProductImage = oi.Product?.ImageUrl,
                    Quantity = oi.Quantity,
                    UnitPrice = oi.UnitPrice
                }).ToList() ?? new List<MyOrderItemDto>();

                var itemCount = items.Sum(i => i.Quantity);

                string itemsSummary = "";
                if (items.Count > 0)
                {
                    var firstFew = items.Take(2).Select(i => $"{i.ProductName} x {i.Quantity}");
                    itemsSummary = string.Join(", ", firstFew);
                    if (items.Count > 2)
                    {
                        itemsSummary += $" (+{items.Count - 2} more)";
                    }
                }

                var (statusText, statusColor) = GetStatusDisplay(o.Status);

                string? deliveryAddress = null;
                if (o.UserAddress != null)
                {
                    var dp = o.UserAddress.DeliveryPointAddress;
                    deliveryAddress = $"Room {o.UserAddress.RoomNumber}";
                    if (dp != null)
                    {
                        deliveryAddress += $", {dp.Name}";
                        if (!string.IsNullOrEmpty(dp.Address))
                        {
                            deliveryAddress += $" ({dp.Address})";
                        }
                    }
                }

                return new MyOrderSummaryDto
                {
                    Id = o.Id,
                    OrderNumber = $"GC-{o.Id.ToString().PadLeft(5, '0')}",
                    OrderDate = o.OrderDate,
                    FormattedDate = o.OrderDate.ToString("dd MMM yyyy"),
                    FormattedTime = o.OrderDate.ToString("hh:mm tt"),
                    Status = o.Status,
                    StatusText = statusText,
                    StatusColor = statusColor,
                    DeliveryType = o.DeliveryType ?? "Standard",
                    Subtotal = o.Subtotal,
                    Discount = o.Discount,
                    DeliveryFee = o.DeliveryFee,
                    TotalAmount = o.TotalAmount,
                    ItemCount = itemCount,
                    ItemsSummary = itemsSummary,
                    DeliveryAddress = deliveryAddress,
                    OrderQRCode = o.OrderQRCode,
                    Items = items
                };
            }).ToList();

            return new PaginatedOrdersDto
            {
                Orders = dtos,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                HasMore = (page * pageSize) < totalCount
            };
        }

        private static (string Text, string Color) GetStatusDisplay(OrderStatus status)
        {
            return status switch
            {
                OrderStatus.StoreConfirmation => ("Order Placed", "#D97706"), // Amber
                OrderStatus.StoreReady => ("Packing Ready", "#D97706"), // Amber
                OrderStatus.OnTheWay => ("Out for Delivery", "#2563EB"), // Blue
                OrderStatus.Completed => ("Delivered", "#059669"), // Emerald Green
                OrderStatus.CanceledByUser => ("Cancelled by You", "#DC2626"), // Red
                OrderStatus.CanceledByStore => ("Cancelled by Store", "#DC2626"), // Red
                OrderStatus.ReturnByUser => ("Returned", "#DC2626"), // Red
                OrderStatus.Paid => ("Paid", "#059669"),
                OrderStatus.COD => ("Cash on Delivery", "#475569"),
                _ => ("Processing", "#475569")
            };
        }
    }
}
