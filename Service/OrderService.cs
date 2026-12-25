using System.Security.Cryptography;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
        private readonly IDeliveryService _deliveryService;
        private readonly IOrderRealtimeService _realtime;
        private readonly IWalletService _walletService;
        private readonly IFlashSalePricingService _flashSalePricing;
        private readonly ApplicationDbContext _dbContext;
        private readonly Cloudinary _cloudinary;

        public OrderService(
            IOrderRepository orderRepository,
            IProductRepository productRepository,
            IBasketRepository basketRepo,
            ICheckoutService checkoutService,
            IUserAddressService userAddressService,
            IUserAddressRepository userAddressRepo,
            IDeliveryService deliveryService,
            IOrderRealtimeService realtime,
            IWalletService walletService,
            IFlashSalePricingService flashSalePricing,
            ApplicationDbContext dbContext,
            IConfiguration configuration
        )
        {
            _orderRepository = orderRepository;
            _productRepository = productRepository;
            _basketRepo = basketRepo;
            _checkoutService = checkoutService;
            _userAddressService = userAddressService;
            _userAddressRepo = userAddressRepo;
            _deliveryService = deliveryService;
            _realtime = realtime;
            _walletService = walletService;
            _flashSalePricing = flashSalePricing;
            _dbContext = dbContext;

            var account = new Account(
               configuration["Cloudinary:CloudName"],
               configuration["Cloudinary:ApiKey"],
               configuration["Cloudinary:ApiSecret"]
            );

            _cloudinary = new Cloudinary(account);
        }
        private async Task DeductStockAtomicAsync(IEnumerable<(int ProductId, int Quantity)> items)
        {
            var requestedList = items.ToList();
            if (requestedList.Count == 0)
                throw new InvalidOperationException("Order must contain at least one item.");

            foreach (var item in requestedList)
            {
                if (item.Quantity <= 0)
                    throw new InvalidOperationException("Item quantity must be at least 1.");
            }

            var grouped = requestedList
                .GroupBy(i => i.ProductId)
                .Select(g => (ProductId: g.Key, Qty: g.Sum(x => x.Quantity)))
                .OrderBy(x => x.ProductId)
                .ToList();

            foreach (var (productId, qty) in grouped)
            {
                int affected = await _dbContext.Products
                    .Where(p => p.Id == productId && p.StockQuantity >= qty)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity - qty));

                if (affected == 0)
                {
                    var info = await _dbContext.Products
                        .AsNoTracking()
                        .Where(p => p.Id == productId)
                        .Select(p => new { p.Name, p.StockQuantity })
                        .FirstOrDefaultAsync();

                    if (info == null)
                        throw new InvalidOperationException($"Product with ID {productId} not found.");
                    if (info.StockQuantity <= 0)
                        throw new InvalidOperationException($"'{info.Name}' is currently out of stock.");

                    throw new InvalidOperationException(
                        $"Insufficient stock for '{info.Name}' (Available: {info.StockQuantity}, Requested: {qty}).");
                }

                int updatedStock = await _dbContext.Products
                    .AsNoTracking()
                    .Where(p => p.Id == productId)
                    .Select(p => p.StockQuantity)
                    .FirstOrDefaultAsync();

                await _dbContext.ProductVariants
                    .Where(v => v.ProductId == productId && v.IsDefault)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, updatedStock));
            }
        }

        public async Task RestoreStockForOrderAsync(Order order, CancellationToken ct = default)
        {
            if (!order.IsStockDeducted) return;

            var orderItems = await _dbContext.OrderItems
                .AsNoTracking()
                .Where(oi => oi.OrderId == order.Id && oi.Quantity > 0)
                .ToListAsync(ct);

            var grouped = orderItems
                .GroupBy(i => i.ProductId)
                .Select(g => (ProductId: g.Key, Qty: g.Sum(x => x.Quantity)))
                .OrderBy(x => x.ProductId)
                .ToList();

            foreach (var (productId, qty) in grouped)
            {
                await _dbContext.Products
                    .Where(p => p.Id == productId)
                    .ExecuteUpdateAsync(s => s.SetProperty(p => p.StockQuantity, p => p.StockQuantity + qty), ct);

                int restoredStock = await _dbContext.Products
                    .AsNoTracking()
                    .Where(p => p.Id == productId)
                    .Select(p => p.StockQuantity)
                    .FirstOrDefaultAsync(ct);

                await _dbContext.ProductVariants
                    .Where(v => v.ProductId == productId && v.IsDefault)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.StockQuantity, restoredStock), ct);
            }

            order.IsStockDeducted = false;
            await _flashSalePricing.RestoreFlashDealClaimsAsync(orderItems, ct);
            await _dbContext.SaveChangesAsync(ct);
        }

        public async Task<Order> CreateOrderAsync(string userId, List<OrderItemRequest> items)
        {
            if (items == null || items.Count == 0)
                throw new InvalidOperationException("Order must contain at least one item.");

            var reqIds = items.Select(i => i.ProductId).Distinct().ToList();
            var productMap = await _dbContext.Products
                .AsNoTracking()
                .Where(p => reqIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            Order? createdOrder = null;
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _dbContext.Database.BeginTransactionAsync();
                await DeductStockAtomicAsync(items.Select(i => (i.ProductId, i.Quantity)));

                var order = new Order
                {
                    UserId = userId,
                    OrderDate = DateTime.UtcNow,
                    IsStockDeducted = true,
                    OrderItems = new List<OrderItem>()
                };

                decimal totalAmount = 0;
                foreach (var item in items)
                {
                    if (!productMap.TryGetValue(item.ProductId, out var product))
                        throw new InvalidOperationException($"Product with ID {item.ProductId} not found.");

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
                await tx.CommitAsync();
                createdOrder = order;
            });

            return createdOrder!;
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
                throw new InvalidOperationException("Basket is empty.");

            var basketIds = basket.BasketItems.Select(bi => bi.ProductId).Distinct().ToList();
            var productMap = await _dbContext.Products
                .AsNoTracking()
                .Where(p => basketIds.Contains(p.Id))
                .ToDictionaryAsync(p => p.Id);

            Order? createdOrder = null;
            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _dbContext.Database.BeginTransactionAsync();
                await DeductStockAtomicAsync(basket.BasketItems.Select(i => (i.ProductId, i.Quantity)));

                var order = new Order
                {
                    UserId = request.UserId,
                    Status = Models.Constants.OrderStatus.StoreConfirmation,
                    IsStockDeducted = true,
                    OrderItems = new List<OrderItem>()
                };

                decimal total = 0;
                foreach (var item in basket.BasketItems)
                {
                    if (!productMap.TryGetValue(item.ProductId, out var product)) continue;

                    decimal unitPx = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;
                    order.OrderItems.Add(new OrderItem
                    {
                        ProductId = product.Id,
                        Quantity = item.Quantity,
                        UnitPrice = unitPx
                    });

                    total += unitPx * item.Quantity;
                }

                order.TotalAmount = total;
                await _orderRepository.AddOrderAsync(order);
                await _basketRepo.ClearBasketAsync(request.UserId);
                await tx.CommitAsync();
                createdOrder = order;
            });

            return createdOrder!;
        }
        public async Task UpdateOrderStatusAsync(int orderId, OrderStatus newStatus)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);

            if (order == null)
                throw new Exception("Order not found");

            // Optional: validate allowed transitions (e.g., can't go from Delivered → Pending)
            if (!IsValidTransition(order.Status, newStatus))
                throw new InvalidOperationException($"Invalid status transition from {order.Status} to {newStatus}");

            bool isCancellation = newStatus is OrderStatus.CanceledByUser or OrderStatus.CanceledByStore or OrderStatus.ReturnByUser;
            if (isCancellation)
            {
                var strategy = _dbContext.Database.CreateExecutionStrategy();
                await strategy.ExecuteAsync(async () =>
                {
                    await using var tx = await _dbContext.Database.BeginTransactionAsync();
                    order.Status = newStatus;
                    await _orderRepository.SaveChangesAsync();
                    await RestoreStockForOrderAsync(order);
                    await _walletService.RefundCancelledOrderAsync(order, order.UserId);
                    await tx.CommitAsync();
                });
            }
            else
            {
                order.Status = newStatus;
                await _orderRepository.SaveChangesAsync();
            }

            _ = _realtime.NotifyOrderChangedAsync(
                order.Id,
                order.Status,
                order.UserId,
                order.SellerId,
                order.RiderId,
                order.Seller?.StoreName,
                order.RiderName,
                order.RiderPhone,
                customerMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} status: {order.Status}.",
                sellerMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} status: {order.Status}.",
                riderMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} status: {order.Status}.");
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
                    AdditionalInfo = request.AdditionalInfo,
                    PinCode = request.PinCode,
                    Latitude = request.Latitude,
                    Longitude = request.Longitude
                }, userId);
                userAddress = await _userAddressRepo.GetByIdAsync(userId);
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
                    if (!string.IsNullOrWhiteSpace(request.PinCode))
                    {
                        userAddress.PinCode = request.PinCode.Trim();
                    }
                    if (request.Latitude.HasValue && request.Longitude.HasValue)
                    {
                        userAddress.Latitude = request.Latitude;
                        userAddress.Longitude = request.Longitude;
                    }
                    await _userAddressRepo.UpdateAsync(userAddress);
                }
                userAddressId = userAddress.Id;
            }

            int resolvedPointId = request.DeliveryPointId > 0 ? request.DeliveryPointId : (userAddress?.DeliveryPointId ?? 0);
            var targetDeliveryPoint = await _dbContext.DeliveryPointAddresses
                .AsNoTracking()
                .FirstOrDefaultAsync(dp => dp.Id == resolvedPointId);

            double? customerLat = request.Latitude ?? userAddress?.Latitude;
            double? customerLng = request.Longitude ?? userAddress?.Longitude;
            string? customerPin = !string.IsNullOrWhiteSpace(request.PinCode) ? request.PinCode : userAddress?.PinCode;

            var summaryRequest = new CheckoutSummaryRequestDto
            {
                CartItems = request.Items.Select(x => new CartItemDto
                {
                    ProductId = x.ProductId,
                    Quantity = x.Quantity
                }).ToList(),
                CouponCode = request.CouponCode,
                DeliveryType = request.DeliveryType,
                DeliveryPointId = resolvedPointId > 0 ? resolvedPointId : null,
                PinCode = customerPin,
                Latitude = customerLat,
                Longitude = customerLng
            };

            var summary = await _checkoutService.CalculateSummaryAsync(summaryRequest, userId);
            if (!summary.AllStoresDeliverable)
            {
                throw new InvalidOperationException(
                    summary.DeliveryRestrictionMessage ?? "One or more stores cannot deliver to your selected locality or distance range.");
            }

            bool isFullWalletPayment = string.Equals(request.DeliveryType, "Wallet", StringComparison.OrdinalIgnoreCase);
            if (isFullWalletPayment)
            {
                var (walletOk, walletErr) = await _walletService.ValidateFullWalletBalanceAsync(userId, summary.GrandTotal);
                if (!walletOk)
                    throw new InvalidOperationException(walletErr ?? "Insufficient wallet balance for full wallet payment.");
            }

            var feeConfig = await _deliveryService.GetDeliveryFeeConfigAsync();
            var reqIds = request.Items.Select(i => i.ProductId).Distinct().ToList();
            var products = await _dbContext.Products
                .AsNoTracking()
                .Include(p => p.Seller)
                    .ThenInclude(s => s!.AllowedZones)
                .Include(p => p.Category)
                    .ThenInclude(c => c!.Section)
                .Where(p => reqIds.Contains(p.Id))
                .ToListAsync();

            var productMap = products.ToDictionary(p => p.Id);
            var (activeFlashSale, dealMap) = await _flashSalePricing.GetActiveDealMapAsync(reqIds);
            foreach (var item in request.Items)
            {
                if (!productMap.ContainsKey(item.ProductId))
                    throw new InvalidOperationException($"Product with ID {item.ProductId} not found.");
            }

            // Group cart items by SellerId -> strictly 1 OrderId per Seller so 1 Rider can serve 1 OrderId
            var storeGroups = request.Items
                .GroupBy(i => productMap[i.ProductId].SellerId)
                .ToList();

            string checkoutBatchId = $"CHK-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}";
            bool isSelfPickup = request.DeliveryType?.ToLower() is "pickup" or "takeaway";
            var placedWalletOrders = new List<(int OrderId, string OrderNumber, decimal Amount)>();

            var response = new OrderResponseDto
            {
                CheckoutBatchId = checkoutBatchId,
                OrderCount = storeGroups.Count,
                CombinedDeliveryFee = summary.DeliveryFee,
                CombinedTotalAmount = summary.GrandTotal,
                Orders = new List<SplitOrderSummaryDto>()
            };

            decimal totalBeforeDiscount = summary.Subtotal > 0 ? summary.Subtotal : 1m;
            var notifications = new List<(Order Order, string StoreName, decimal StoreTotal)>();

            var strategy = _dbContext.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _dbContext.Database.BeginTransactionAsync();

                response.OrderId = 0;
                response.QRCodeUrl = string.Empty;
                response.Orders.Clear();
                placedWalletOrders.Clear();
                notifications.Clear();

                await DeductStockAtomicAsync(request.Items.Select(i => (i.ProductId, i.Quantity)));
                if (activeFlashSale != null && dealMap.Count > 0)
                {
                    await _flashSalePricing.ClaimFlashDealsAtomicAsync(
                        activeFlashSale,
                        dealMap,
                        userId,
                        request.Items.Select(i => (i.ProductId, i.Quantity)));
                }

                decimal remainingDiscount = summary.Discount;

                for (int idx = 0; idx < storeGroups.Count; idx++)
                {
                    var grp = storeGroups[idx];
                    decimal storeSubtotal = 0m;
                    var orderItems = new List<OrderItem>();
                    Seller? storeSeller = null;
                    string sectionName = "Grocery";

                    foreach (var item in grp)
                    {
                        var product = productMap[item.ProductId];
                        storeSeller ??= product.Seller;
                        if (product.Category?.Section != null)
                            sectionName = product.Category.Section.Name;

                        decimal normalPx = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;
                        bool isFlashItem = activeFlashSale != null && dealMap.TryGetValue(product.Id, out var fsp);
                        decimal unitPx = (isFlashItem && dealMap[product.Id].DealPrice is > 0)
                            ? dealMap[product.Id].DealPrice!.Value
                            : normalPx;
                        storeSubtotal += unitPx * item.Quantity;

                        orderItems.Add(new OrderItem
                        {
                            ProductId = item.ProductId,
                            Quantity = item.Quantity,
                            UnitPrice = unitPx,
                            FlashSaleProductId = isFlashItem ? dealMap[product.Id].Id : null
                        });
                    }

                    decimal storeDiscount = (idx == storeGroups.Count - 1)
                        ? remainingDiscount
                        : Math.Round(summary.Discount * (storeSubtotal / totalBeforeDiscount), 2);
                    remainingDiscount = Math.Max(0m, remainingDiscount - storeDiscount);

                    decimal storeNet = Math.Max(0m, storeSubtotal - storeDiscount);
                    // Option A: Calculate per-store distance + locality delivery fee independently
                    var eval = _deliveryService.EvaluateDeliveryForStore(
                        storeSeller,
                        targetDeliveryPoint,
                        customerLat,
                        customerLng,
                        customerPin,
                        storeNet,
                        request.DeliveryType,
                        feeConfig);

                    if (!eval.IsDeliverable)
                        throw new InvalidOperationException(eval.RestrictionReason ?? "Selected location is out of delivery range.");

                    decimal storeDeliveryFee = eval.DeliveryFee;
                    decimal storeGrandTotal = storeNet + storeDeliveryFee;
                    decimal riderPayout = isSelfPickup ? 0m : eval.RiderPayout;
                    string deliveryPin = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();

                    var order = new Order
                    {
                        UserId = userId,
                        SellerId = grp.Key != Guid.Empty ? grp.Key : null,
                        CheckoutBatchId = checkoutBatchId,
                        OrderDate = DateTime.UtcNow,
                        TotalAmount = storeGrandTotal,
                        Subtotal = storeSubtotal,
                        Discount = storeDiscount,
                        DeliveryFee = storeDeliveryFee,
                        RiderPayout = riderPayout,
                        DistanceKm = eval.DistanceKm,
                        DeliveryPinCode = eval.PinCode,
                        CouponCode = request.CouponCode,
                        DeliveryType = string.IsNullOrWhiteSpace(request.DeliveryType) ? "COD" : request.DeliveryType,
                        UserAddressId = userAddressId,
                        Status = OrderStatus.StoreConfirmation,
                        IsStockDeducted = true,
                        OrderItems = orderItems,
                        OrderQRCode = $"GROCART-{Guid.NewGuid().ToString("N")[..10].ToUpperInvariant()}",
                        OtpCode = deliveryPin,
                        OtpExpiresAt = DateTime.UtcNow.AddHours(24),
                        OtpVerified = false,
                        OtpAttempts = 0
                    };

                    await _orderRepository.AddOrderAsync(order);
                    placedWalletOrders.Add((order.Id, $"GC-{order.Id.ToString().PadLeft(5, '0')}", storeGrandTotal));
                    notifications.Add((order, storeSeller?.StoreName ?? "GroCart Store", storeGrandTotal));

                    var splitSummary = new SplitOrderSummaryDto
                    {
                        OrderId = order.Id,
                        OrderNumber = $"GC-{order.Id.ToString().PadLeft(5, '0')}",
                        StoreName = storeSeller?.StoreName ?? "GroCart Store",
                        SectionName = sectionName,
                        DeliveryFee = storeDeliveryFee,
                        TotalAmount = storeGrandTotal,
                        DeliveryPin = deliveryPin,
                        DistanceKm = eval.DistanceKm,
                        QRCodeUrl = order.OrderQRCode ?? ""
                    };
                    response.Orders.Add(splitSummary);

                    if (idx == 0)
                    {
                        response.OrderId = order.Id;
                        response.QRCodeUrl = order.OrderQRCode ?? "";
                    }
                }

                if (isFullWalletPayment && placedWalletOrders.Count > 0)
                {
                    await _walletService.DebitForSplitOrdersAsync(userId, placedWalletOrders);
                }

                await _basketRepo.ClearBasketAsync(userId);
                await tx.CommitAsync();
            });

            foreach (var (order, storeName, storeGrandTotal) in notifications)
            {
                _ = _realtime.NotifyOrderChangedAsync(
                    order.Id,
                    order.Status,
                    order.UserId,
                    order.SellerId,
                    null,
                    storeName,
                    null,
                    null,
                    customerMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} sent to {storeName}.",
                    sellerMessage: $"New order #GC-{order.Id.ToString().PadLeft(5, '0')} received (₹{storeGrandTotal:0.00})!",
                    riderMessage: null);
            }

            return response;
        }
        public async Task<Order> GenerateOtpForOrderAsync(int orderId)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);
            if (order == null)
                throw new Exception("Order not found");

            if (order.Status != OrderStatus.OnTheWay && order.Status != OrderStatus.StoreReady)
                throw new InvalidOperationException("OTP can only be generated once the order is ready or out for delivery");

            order.OtpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            order.OtpExpiresAt = DateTime.UtcNow.AddHours(24);
            order.OtpVerified = false;
            order.OtpAttempts = 0;

            var saved = await _orderRepository.UpdateOrderAsync(order);
            _ = _realtime.NotifyOrderChangedAsync(
                saved.Id,
                saved.Status,
                saved.UserId,
                saved.SellerId,
                saved.RiderId,
                saved.Seller?.StoreName,
                saved.RiderName,
                saved.RiderPhone,
                customerMessage: $"Order #GC-{saved.Id.ToString().PadLeft(5, '0')} is now Out for Delivery!",
                sellerMessage: $"Order #GC-{saved.Id.ToString().PadLeft(5, '0')} is Out for Delivery.",
                riderMessage: $"Order #GC-{saved.Id.ToString().PadLeft(5, '0')} is Out for Delivery.");
            return saved;
        }
        private bool IsValidTransition(OrderStatus current, OrderStatus next)
        {
            return current switch
            {
                OrderStatus.StoreConfirmation => next is OrderStatus.StoreReady or OrderStatus.Paid or OrderStatus.OnTheWay or OrderStatus.CanceledByStore or OrderStatus.CanceledByUser,
                OrderStatus.Paid => next is OrderStatus.StoreReady or OrderStatus.OnTheWay or OrderStatus.CanceledByStore or OrderStatus.CanceledByUser,
                OrderStatus.StoreReady => next is OrderStatus.OnTheWay or OrderStatus.CanceledByStore or OrderStatus.CanceledByUser,
                OrderStatus.OnTheWay => next is OrderStatus.Completed or OrderStatus.CanceledByStore,
                _ => false
            };
        }

        public async Task<Order> MarkOrderAsShippedAsync(int orderId)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);
            if (order == null)
                throw new Exception("Order not found");

            if (order.Status is not (OrderStatus.StoreConfirmation or OrderStatus.StoreReady or OrderStatus.Paid))
                throw new InvalidOperationException("Only confirmed or store-ready orders can be marked as out for delivery");

            order.Status = OrderStatus.OnTheWay;
            order.PickedUpAt ??= DateTime.UtcNow;
            if (string.IsNullOrWhiteSpace(order.OtpCode))
                order.OtpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            order.OtpExpiresAt = DateTime.UtcNow.AddHours(24);
            order.OtpVerified = false;
            order.OtpAttempts = 0;

            var saved = await _orderRepository.UpdateOrderAsync(order);
            _ = _realtime.NotifyOrderChangedAsync(
                saved.Id,
                saved.Status,
                saved.UserId,
                saved.SellerId,
                saved.RiderId,
                saved.Seller?.StoreName,
                saved.RiderName,
                saved.RiderPhone,
                customerMessage: $"Order #GC-{saved.Id.ToString().PadLeft(5, '0')} is now Out for Delivery!",
                sellerMessage: $"Order #GC-{saved.Id.ToString().PadLeft(5, '0')} is Out for Delivery.",
                riderMessage: $"Order #GC-{saved.Id.ToString().PadLeft(5, '0')} is Out for Delivery.");
            return saved;
        }

        public async Task<bool> VerifyOtp(int orderId, string otp)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);
            if (order == null || string.IsNullOrWhiteSpace(otp))
                return false;

            if (order.OtpAttempts >= 5)
                return false;

            order.OtpAttempts++;
            if (string.Equals(order.OtpCode?.Trim(), otp.Trim(), StringComparison.Ordinal))
            {
                order.OtpVerified = true;
                await _orderRepository.UpdateOrderAsync(order);
                return true;
            }

            await _orderRepository.UpdateOrderAsync(order);
            return false;
        }

        public async Task<bool> ResendOtp(int orderId)
        {
            var order = await _orderRepository.GetOrderByIdAsync(orderId);
            if (order == null)
                return false;

            if (string.IsNullOrWhiteSpace(order.OtpCode))
                order.OtpCode = RandomNumberGenerator.GetInt32(100000, 1000000).ToString();
            order.OtpExpiresAt = DateTime.UtcNow.AddHours(24);
            order.OtpAttempts = 0;
            await _orderRepository.UpdateOrderAsync(order);
            return true;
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

                var firstProduct = o.OrderItems?.FirstOrDefault()?.Product;
                string? sectionName = firstProduct?.Category?.Section?.Name;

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
                    CheckoutBatchId = o.CheckoutBatchId,
                    StoreName = o.Seller?.StoreName ?? "GroCart Store",
                    SectionName = sectionName ?? "Grocery",
                    RiderName = o.RiderName,
                    RiderPhone = o.RiderPhone,
                    DeliveryPin = o.OtpCode,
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
