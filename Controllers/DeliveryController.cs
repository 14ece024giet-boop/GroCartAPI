using System.Security.Claims;
using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Controllers
{
    public class CompleteDeliveryRequest
    {
        public string? OtpCode { get; set; }
    }

    [Route("api/[controller]")]
    [ApiController]
    public class DeliveryController : ControllerBase
    {
        private readonly IDeliveryService _deliveryService;
        private readonly IOrderService _orderService;
        private readonly ApplicationDbContext _db;
        private readonly IOrderRealtimeService _realtime;
        private readonly IWalletService _walletService;

        public DeliveryController(
            IDeliveryService deliveryService,
            IOrderService orderService,
            ApplicationDbContext db,
            IOrderRealtimeService realtime,
            IWalletService walletService)
        {
            _deliveryService = deliveryService;
            _orderService = orderService;
            _db = db;
            _realtime = realtime;
            _walletService = walletService;
        }

        [HttpGet("fee-config")]
        public async Task<IActionResult> GetDeliveryFeeConfig()
        {
            var config = await _deliveryService.GetDeliveryFeeConfigAsync();
            return Ok(new { success = true, data = config });
        }

        [HttpPut("fee-config")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateDeliveryFeeConfig([FromBody] DeliveryFeeConfig request)
        {
            if (request.FreeDeliveryThreshold < 0
                || request.StandardDeliveryFee < 0
                || request.BaseDistanceKm < 0
                || request.PerKmFeeAfterBase < 0
                || request.MaxDeliveryRadiusKm < 0
                || request.MinRiderPayout < 0
                || request.DefaultProductCommissionPercent < 0
                || request.DefaultProductCommissionPercent > 100
                || request.MaxRiderCodLimit < 0)
            {
                return BadRequest(new { success = false, message = "Invalid negative delivery, commission (0-100%), or COD limit values." });
            }

            var updated = await _deliveryService.UpdateDeliveryFeeConfigAsync(request);
            return Ok(new { success = true, message = "Delivery fee & radius configuration updated successfully.", data = updated });
        }

        /// <summary>
        /// Checks serviceability and estimated per-store distances for a PIN code / Locality / Coordinates.
        /// If no query params are supplied and the user is authenticated, uses their saved UserAddress.
        /// </summary>
        [AllowAnonymous]
        [HttpGet("serviceability")]
        public async Task<IActionResult> CheckServiceability(
            [FromQuery] string? pinCode = null,
            [FromQuery] int? deliveryPointId = null,
            [FromQuery] double? latitude = null,
            [FromQuery] double? longitude = null,
            CancellationToken ct = default)
        {
            var config = await _deliveryService.GetDeliveryFeeConfigAsync();
            bool hasSavedAddress = false;
            string? resolvedPin = string.IsNullOrWhiteSpace(pinCode) ? null : pinCode.Trim();
            DeliveryPointAddress? point = null;

            bool noExplicitInputs = resolvedPin == null && !(deliveryPointId > 0) && !latitude.HasValue && !longitude.HasValue;
            if (noExplicitInputs)
            {
                string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrWhiteSpace(currentUserId))
                {
                    var savedAddr = await _db.UserAddresses
                        .AsNoTracking()
                        .Include(ua => ua.DeliveryPointAddress)
                        .FirstOrDefaultAsync(ua => ua.UserId == currentUserId, ct);

                    if (savedAddr != null)
                    {
                        hasSavedAddress = true;
                        point = savedAddr.DeliveryPointAddress;
                        resolvedPin = !string.IsNullOrWhiteSpace(savedAddr.PinCode) ? savedAddr.PinCode.Trim() : point?.PinCode;
                        latitude = savedAddr.Latitude;
                        longitude = savedAddr.Longitude;
                    }
                    else
                    {
                        return Ok(new
                        {
                            success = true,
                            hasSavedAddress = false,
                            needsLocationSetup = true,
                            serviceable = true,
                            message = "Please set your delivery area or PIN code to verify availability.",
                            stores = Array.Empty<object>(),
                            config
                        });
                    }
                }
            }

            if (deliveryPointId is > 0)
            {
                point = await _db.DeliveryPointAddresses.AsNoTracking().FirstOrDefaultAsync(dp => dp.Id == deliveryPointId.Value, ct);
                if (point == null)
                {
                    return Ok(new
                    {
                        success = true,
                        hasSavedAddress,
                        serviceable = false,
                        pinCode = resolvedPin,
                        message = "Selected locality does not exist or is not active yet. We are starting soon in your area!",
                        stores = Array.Empty<object>(),
                        config
                    });
                }
                resolvedPin ??= point.PinCode;
            }
            else if (resolvedPin != null && point == null)
            {
                point = await _db.DeliveryPointAddresses.AsNoTracking()
                    .FirstOrDefaultAsync(dp => dp.PinCode == resolvedPin && dp.IsActive, ct)
                    ?? await _db.DeliveryPointAddresses.AsNoTracking().FirstOrDefaultAsync(dp => dp.PinCode == resolvedPin, ct);
            }

            if (point != null && !point.IsActive)
            {
                return Ok(new
                {
                    success = true,
                    hasSavedAddress,
                    serviceable = false,
                    pinCode = resolvedPin ?? point.PinCode,
                    locality = new { point.Id, point.Name, point.PinCode, point.City, point.Latitude, point.Longitude, point.IsActive },
                    message = $"We are not servicing '{point.Name}'{(string.IsNullOrEmpty(point.PinCode) ? "" : $" (PIN {point.PinCode})")} yet. Starting soon!",
                    stores = Array.Empty<object>(),
                    config
                });
            }

            // If user entered a custom PIN code not matching any active locality and provided no custom GPS coordinates inside a store zone
            if (resolvedPin != null && !latitude.HasValue && !longitude.HasValue)
            {
                bool pinExistsInActivePoints = await _db.DeliveryPointAddresses
                    .AsNoTracking()
                    .AnyAsync(dp => dp.IsActive && dp.PinCode == resolvedPin, ct);
                bool pinExistsInSellers = await _db.Sellers
                    .AsNoTracking()
                    .AnyAsync(s => s.IsApproved && s.PinCode == resolvedPin, ct);

                if (!pinExistsInActivePoints && !pinExistsInSellers)
                {
                    return Ok(new
                    {
                        success = true,
                        hasSavedAddress,
                        serviceable = false,
                        pinCode = resolvedPin,
                        locality = point != null ? new { point.Id, point.Name, point.PinCode, point.City, point.Latitude, point.Longitude, point.IsActive } : null,
                        message = $"We are not servicing PIN {resolvedPin} yet — starting soon in your area!",
                        stores = Array.Empty<object>(),
                        config
                    });
                }
            }

            var sellers = await _db.Sellers
                .AsNoTracking()
                .Include(s => s.AllowedZones)
                .Where(s => s.IsApproved)
                .ToListAsync(ct);

            var evaluations = sellers.Select(s =>
            {
                var eval = _deliveryService.EvaluateDeliveryForStore(s, point, latitude, longitude, resolvedPin, 0m, "COD", config);
                return new
                {
                    sellerId = s.Id,
                    storeName = s.StoreName,
                    city = s.City,
                    pinCode = s.PinCode,
                    isDeliverable = eval.IsDeliverable,
                    distanceKm = eval.DistanceKm,
                    maxRadiusKm = eval.MaxDeliveryRadiusKm,
                    estimatedBaseFee = eval.BaseDeliveryFee,
                    estimatedExtraDistanceFee = eval.ExtraDistanceFee,
                    estimatedDeliveryFee = eval.DeliveryFee,
                    restrictionReason = eval.RestrictionReason
                };
            }).ToList();

            bool anyServiceable = evaluations.Any(e => e.isDeliverable);
            string? firstReason = evaluations.Select(e => e.restrictionReason).FirstOrDefault(r => !string.IsNullOrWhiteSpace(r));

            return Ok(new
            {
                success = true,
                hasSavedAddress,
                serviceable = anyServiceable,
                pinCode = resolvedPin ?? point?.PinCode,
                locality = point != null ? new { point.Id, point.Name, point.PinCode, point.City, point.Latitude, point.Longitude, point.IsActive } : null,
                message = anyServiceable
                    ? "Your location is serviceable!"
                    : firstReason ?? "We are not servicing your area yet — starting soon!",
                stores = evaluations,
                config
            });
        }

        [HttpPost("order-details")]
        [Authorize]
        public async Task<IActionResult> GetOrderDetails([FromBody] OrderIdRequest request)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var orderEntity = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Seller)
                .FirstOrDefaultAsync(o => o.Id == request.OrderId);
            if (orderEntity == null)
                return NotFound(new { success = false, message = "Order not found." });

            bool canRiderInspectOpenPickup = User.IsInRole("Rider") && orderEntity.Status == OrderStatus.StoreReady && orderEntity.RiderId == null;
            if (!User.IsInRole("Admin") &&
                orderEntity.UserId != currentUserId &&
                orderEntity.RiderId != currentUserId &&
                orderEntity.Seller?.UserId != currentUserId &&
                !canRiderInspectOpenPickup)
            {
                return Forbid();
            }

            var result = await _deliveryService.GetDeliveryOrderDetailsAsync(request.OrderId);

            if (result == null)
            {
                return NotFound(new { success = false, message = "Order not found." });
            }

            return Ok(new { success = true, data = result });
        }

        /// <summary>
        /// Open Rider Pool: lists orders marked StoreReady that do NOT have a Rider appointed yet (RiderId == null).
        /// Strictly 1 Rider will be appointed per OrderId.
        /// </summary>
        [HttpGet("available-pickups")]
        [Authorize(Roles = "Rider,Admin")]
        public async Task<IActionResult> GetAvailablePickups(CancellationToken ct)
        {
            var pickups = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Seller)
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.DeliveryPointAddress)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                        .ThenInclude(p => p.Category)
                            .ThenInclude(c => c!.Section)
                .Where(o => o.Status == OrderStatus.StoreReady && o.RiderId == null)
                .OrderBy(o => o.StoreReadyAt ?? o.OrderDate)
                .Select(o => new
                {
                    orderId = o.Id,
                    orderNumber = $"GC-{o.Id.ToString().PadLeft(5, '0')}",
                    storeName = o.Seller != null ? o.Seller.StoreName : "GroCart Store",
                    storeAddress = o.Seller != null ? (o.Seller.Address ?? "Township Store") : "Township Store",
                    sectionName = o.OrderItems.Select(oi => oi.Product.Category!.Section!.Name).FirstOrDefault() ?? "Grocery",
                    dropPoint = o.UserAddress != null && o.UserAddress.DeliveryPointAddress != null ? o.UserAddress.DeliveryPointAddress.Name : "Township Drop",
                    roomNumber = o.UserAddress != null ? o.UserAddress.RoomNumber : "",
                    itemCount = o.OrderItems.Sum(oi => oi.Quantity),
                    deliveryType = o.DeliveryType ?? "COD",
                    amountToCollect = o.DeliveryType == "COD" ? o.TotalAmount : 0m,
                    riderPayout = o.RiderPayout > 0 ? o.RiderPayout : 25m,
                    storeReadyAt = o.StoreReadyAt ?? o.OrderDate
                })
                .ToListAsync(ct);

            return Ok(new { success = true, data = pickups });
        }

        /// <summary>
        /// Lists deliveries currently appointed to the logged-in Rider (strictly RiderId == currentUserId).
        /// </summary>
        [HttpGet("my-deliveries")]
        [Authorize(Roles = "Rider,Admin")]
        public async Task<IActionResult> GetMyDeliveries(CancellationToken ct)
        {
            string? riderUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(riderUserId))
                return Unauthorized(new { success = false, message = "Rider not authenticated." });

            var orders = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Seller)
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.DeliveryPointAddress)
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.User)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                        .ThenInclude(p => p.Category)
                            .ThenInclude(c => c!.Section)
                .Where(o => o.RiderId == riderUserId)
                .OrderByDescending(o => o.RiderAssignedAt ?? o.OrderDate)
                .Select(o => new
                {
                    orderId = o.Id,
                    orderNumber = $"GC-{o.Id.ToString().PadLeft(5, '0')}",
                    status = o.Status,
                    statusText = o.Status.ToString(),
                    storeName = o.Seller != null ? o.Seller.StoreName : "GroCart Store",
                    storeAddress = o.Seller != null ? (o.Seller.Address ?? "Township Store") : "Township Store",
                    sectionName = o.OrderItems.Select(oi => oi.Product.Category!.Section!.Name).FirstOrDefault() ?? "Grocery",
                    customerName = o.UserAddress != null && o.UserAddress.User != null ? o.UserAddress.User.Name : "Customer",
                    customerPhone = o.UserAddress != null && o.UserAddress.User != null ? o.UserAddress.User.PhoneNumber : "",
                    dropPoint = o.UserAddress != null && o.UserAddress.DeliveryPointAddress != null ? o.UserAddress.DeliveryPointAddress.Name : "Township Drop",
                    roomNumber = o.UserAddress != null ? o.UserAddress.RoomNumber : "",
                    itemCount = o.OrderItems.Sum(oi => oi.Quantity),
                    deliveryType = o.DeliveryType ?? "COD",
                    amountToCollect = o.DeliveryType == "COD" ? o.TotalAmount : 0m,
                    riderPayout = o.RiderPayout > 0 ? o.RiderPayout : 25m,
                    riderAssignedAt = o.RiderAssignedAt,
                    pickedUpAt = o.PickedUpAt,
                    deliveredAt = o.DeliveredAt
                })
                .ToListAsync(ct);

            return Ok(new { success = true, data = orders });
        }

        /// <summary>
        /// Atomic appointment: Appoints strictly 1 Rider to 1 OrderId if RiderId IS NULL and Status == StoreReady.
        /// </summary>
        [HttpPost("orders/{orderId}/accept")]
        [Authorize(Roles = "Rider,Admin")]
        public async Task<IActionResult> AcceptOrder(int orderId, CancellationToken ct)
        {
            string? riderUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(riderUserId))
                return Unauthorized(new { success = false, message = "Rider not authenticated." });

            var config = await _deliveryService.GetDeliveryFeeConfigAsync();
            var (blockedByCod, currentCod, codLimit) = await _walletService.CheckRiderCodLimitAsync(riderUserId, config, ct);
            if (blockedByCod)
            {
                return BadRequest(new
                {
                    success = false,
                    message = $"COD cash limit reached (₹{currentCod:0.00} held / ₹{codLimit:0.00} limit). Settle your COD cash with Admin before claiming new pickups."
                });
            }

            var riderUser = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == riderUserId, ct);
            string riderName = riderUser?.Name ?? User.Identity?.Name ?? "Delivery Partner";
            string riderPhone = riderUser?.PhoneNumber ?? "";
            DateTime now = DateTime.UtcNow;

            // Atomic single-writer update guarantees two riders cannot claim the same OrderId
            int updated = await _db.Orders
                .Where(o => o.Id == orderId && o.Status == OrderStatus.StoreReady && o.RiderId == null)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(o => o.RiderId, riderUserId)
                    .SetProperty(o => o.RiderName, riderName)
                    .SetProperty(o => o.RiderPhone, riderPhone)
                    .SetProperty(o => o.RiderAssignedAt, now), ct);

            if (updated == 0)
            {
                return Conflict(new
                {
                    success = false,
                    message = $"Order #{orderId} was already claimed by another rider or is not StoreReady."
                });
            }

            var claimed = await _db.Orders.AsNoTracking().Include(o => o.Seller).FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (claimed != null)
            {
                await _realtime.NotifyOrderChangedAsync(
                    claimed.Id,
                    claimed.Status,
                    claimed.UserId,
                    claimed.SellerId,
                    claimed.RiderId,
                    claimed.Seller?.StoreName,
                    claimed.RiderName,
                    claimed.RiderPhone,
                    customerMessage: $"Rider {riderName} is appointed to #GC-{orderId.ToString().PadLeft(5, '0')} and heading to store!",
                    sellerMessage: $"Rider {riderName} claimed #GC-{orderId.ToString().PadLeft(5, '0')} for pickup!",
                    riderMessage: $"Pickup #GC-{orderId.ToString().PadLeft(5, '0')} claimed.",
                    broadcastToRidersPool: true);
            }

            return Ok(new
            {
                success = true,
                message = $"Appointed to Order #GC-{orderId.ToString().PadLeft(5, '0')}. Proceed to store for pickup.",
                orderId,
                riderId = riderUserId,
                riderName
            });
        }

        /// <summary>
        /// Rider confirms pickup from Store -> Status transitions StoreReady -> OnTheWay.
        /// </summary>
        [HttpPost("orders/{orderId}/pickup")]
        [Authorize(Roles = "Rider,Admin")]
        public async Task<IActionResult> ConfirmPickup(int orderId, CancellationToken ct)
        {
            string? riderUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(riderUserId))
                return Unauthorized(new { success = false, message = "Rider not authenticated." });

            var order = await _db.Orders.Include(o => o.Seller).FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order == null)
                return NotFound(new { success = false, message = "Order not found." });

            if (order.RiderId != riderUserId)
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Only the appointed rider can confirm pickup for this OrderId." });

            if (order.Status != OrderStatus.StoreReady)
                return BadRequest(new { success = false, message = $"Order status is {order.Status}; expected StoreReady." });

            order.Status = OrderStatus.OnTheWay;
            order.PickedUpAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            await _realtime.NotifyOrderChangedAsync(
                order.Id,
                order.Status,
                order.UserId,
                order.SellerId,
                order.RiderId,
                order.Seller?.StoreName,
                order.RiderName,
                order.RiderPhone,
                customerMessage: $"Rider {order.RiderName ?? "Partner"} picked up #GC-{order.Id.ToString().PadLeft(5, '0')} — Out for Delivery!",
                sellerMessage: $"Rider {order.RiderName ?? "Partner"} picked up #GC-{order.Id.ToString().PadLeft(5, '0')} from your store!",
                riderMessage: $"Picked up #GC-{order.Id.ToString().PadLeft(5, '0')} — Out for Delivery.");

            return Ok(new
            {
                success = true,
                message = "Pickup confirmed! Order is now Out for Delivery.",
                orderId = order.Id,
                status = order.Status.ToString()
            });
        }

        /// <summary>
        /// Doorstep Delivery PIN verification against Order.OtpCode.
        /// </summary>
        [HttpPost("verify-otp")]
        [Authorize(Roles = "Rider,Admin")]
        public async Task<IActionResult> VerifyDeliveryOtp([FromBody] VerifyOrderOtpRequest request, CancellationToken ct)
        {
            if (request == null || request.OrderId <= 0 || string.IsNullOrWhiteSpace(request.OtpCode))
                return BadRequest(new { success = false, message = "OrderId and OtpCode are required." });

            var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == request.OrderId, ct);
            if (order == null)
                return NotFound(new { success = false, message = "Order not found." });

            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrEmpty(order.RiderId) && order.RiderId != currentUserId && !User.IsInRole("Admin"))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Only the appointed rider can verify OTP for this order." });

            bool verified = await _orderService.VerifyOtp(request.OrderId, request.OtpCode);
            if (!verified)
                return BadRequest(new { success = false, message = "Invalid Delivery PIN (or max attempts reached)." });

            return Ok(new { success = true, message = "Delivery PIN verified successfully." });
        }

        /// <summary>
        /// Rider completes delivery after Customer PIN + Proof Photo.
        /// </summary>
        [HttpPost("orders/{orderId}/complete")]
        [Authorize(Roles = "Rider,Admin")]
        public async Task<IActionResult> CompleteDelivery(
            int orderId,
            [FromBody] CompleteDeliveryRequest? request,
            CancellationToken ct)
        {
            string? riderUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(riderUserId))
                return Unauthorized(new { success = false, message = "Rider not authenticated." });

            var order = await _db.Orders.Include(o => o.Seller).FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order == null)
                return NotFound(new { success = false, message = "Order not found." });

            if (order.RiderId != riderUserId && !User.IsInRole("Admin"))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Only the appointed rider can complete this order." });

            if (!order.OtpVerified)
            {
                if (!string.IsNullOrWhiteSpace(request?.OtpCode))
                {
                    bool verifiedNow = await _orderService.VerifyOtp(orderId, request.OtpCode);
                    if (!verifiedNow)
                        return BadRequest(new { success = false, message = "Invalid Customer Delivery PIN." });
                }
                else
                {
                    return BadRequest(new { success = false, message = "Customer Delivery PIN verification is required before completing delivery." });
                }
            }

            order.Status = OrderStatus.Completed;
            order.DeliveredAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            var config = await _deliveryService.GetDeliveryFeeConfigAsync();
            await _walletService.SettleDeliveredOrderAsync(order, config, ct);

            await _realtime.NotifyOrderChangedAsync(
                order.Id,
                order.Status,
                order.UserId,
                order.SellerId,
                order.RiderId,
                order.Seller?.StoreName,
                order.RiderName,
                order.RiderPhone,
                customerMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} delivered! Thank you for shopping with GroCart.",
                sellerMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} delivered to customer!",
                riderMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} marked Delivered.");

            return Ok(new
            {
                success = true,
                message = $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} delivered successfully!",
                orderId = order.Id,
                deliveredAt = order.DeliveredAt
            });
        }

        [HttpPost("resend-otp")]
        [Authorize(Roles = "Rider,Admin")]
        public async Task<IActionResult> ResendDeliveryOtp([FromBody] OrderIdRequest request)
        {
            bool ok = await _orderService.ResendOtp(request.OrderId);
            if (!ok) return NotFound(new { success = false, message = "Order not found." });

            return Ok(new { success = true, message = "Delivery PIN refreshed on customer's Order Tracking screen." });
        }

        [HttpPost("cancel-order")]
        [Authorize]
        public async Task<IActionResult> CancelOrder([FromBody] OrderIdRequest request, CancellationToken ct)
        {
            var order = await _db.Orders
                .Include(o => o.Seller)
                .FirstOrDefaultAsync(o => o.Id == request.OrderId, ct);
            if (order == null)
                return NotFound(new { success = false, message = "Order not found." });

            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!User.IsInRole("Admin") && order.UserId != userId && order.Seller?.UserId != userId)
                return Forbid();

            if (order.Status == OrderStatus.Completed)
                return BadRequest(new { success = false, message = "Completed orders cannot be cancelled." });

            if (order.Status is OrderStatus.CanceledByUser or OrderStatus.CanceledByStore or OrderStatus.ReturnByUser)
                return BadRequest(new { success = false, message = "Order is already cancelled." });

            var strategy = _db.Database.CreateExecutionStrategy();
            await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await _db.Database.BeginTransactionAsync(ct);
                order.Status = order.UserId == userId ? OrderStatus.CanceledByUser : OrderStatus.CanceledByStore;
                await _db.SaveChangesAsync(ct);

                await _orderService.RestoreStockForOrderAsync(order, ct);
                await _walletService.RefundCancelledOrderAsync(order, userId, ct);
                await tx.CommitAsync(ct);
            });

            await _realtime.NotifyOrderChangedAsync(
                order.Id,
                order.Status,
                order.UserId,
                order.SellerId,
                order.RiderId,
                order.Seller?.StoreName,
                order.RiderName,
                order.RiderPhone,
                customerMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} was cancelled.",
                sellerMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} was cancelled.",
                riderMessage: $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} was cancelled.",
                broadcastToRidersPool: true);

            return Ok(new { success = true, message = "Order cancelled successfully." });
        }
    }
}
