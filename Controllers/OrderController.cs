using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;
        private readonly IAuthService _authService;
        private readonly IUserAddressService _userAddressService;
        private readonly ApplicationDbContext _db;

        public OrderController(
            IOrderService orderService,
            IAuthService authService,
            IUserAddressService userAddressService,
            ApplicationDbContext db)
        {
            _orderService = orderService;
            _authService = authService;
            _userAddressService = userAddressService;
            _db = db;
        }


        [HttpPost("{userId}")]
        public async Task<IActionResult> CreateOrder(string userId, [FromBody] List<OrderItemRequest> items)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            try
            {
                var order = await _orderService.CreateOrderAsync(userId, items);

                return Ok(new ApiResponse<Order>(true, "Order placed successfully.", order));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new ApiResponse<object>(false, ex.Message));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Order failed: {ex.Message}"));
            }
        }

        [HttpGet("{orderId}")]
        public async Task<IActionResult> GetOrderById(int orderId)
        {
            var orderEntity = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Seller)
                .FirstOrDefaultAsync(o => o.Id == orderId);
            if (orderEntity == null)
                return NotFound(new ApiResponse<object>(false, "Order not found."));

            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!User.IsInRole("Admin") &&
                orderEntity.UserId != currentUserId &&
                orderEntity.RiderId != currentUserId &&
                orderEntity.Seller?.UserId != currentUserId)
            {
                return Forbid();
            }

            var order = await _orderService.GetOrderByIdAsync(orderId);
            if (order == null)
                return NotFound(new ApiResponse<object>(false, "Order not found."));

            return Ok(new ApiResponse<Order>(true, "Order retrieved successfully.", order));
        }

        [HttpGet("user/{userId}")]
        public async Task<IActionResult> GetOrdersByUser(string userId)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            var orders = await _orderService.GetUserOrdersAsync(userId);
            return Ok(new ApiResponse<IEnumerable<Order>>(true, "User orders retrieved successfully.", orders));
        }
        [HttpPatch("{orderId}/status")]
        [Authorize(Roles = "Seller,Rider,Admin")]
        public async Task<IActionResult> UpdateOrderStatus(int orderId, [FromBody] OrderStatusUpdateRequest request)
        {
            try
            {
                await _orderService.UpdateOrderStatusAsync(orderId, request.NewStatus);
                return Ok(new ApiResponse<object>(true, "Order status updated successfully."));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new ApiResponse<object>(false, ex.Message));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to update order status: {ex.Message}"));
            }
        }

        [Authorize]
        [HttpPost("place-order")]
        public async Task<IActionResult> PlaceOrder([FromBody] CreateOrderRequestDto request)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            try
            {
                var response = await _orderService.PlaceOrderAsync(request, userId);
                return Ok(new ApiResponse<OrderResponseDto>(true, "Order placed successfully", response));
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new ApiResponse<OrderResponseDto>(false, ex.Message, null));
            }
        }

        [Authorize]
        [HttpGet("my-orders")]
        public async Task<IActionResult> GetMyOrders([FromQuery] string? status = "all", [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            var result = await _orderService.GetMyOrdersAsync(userId, status, page, pageSize);
            return Ok(new ApiResponse<PaginatedOrdersDto>(true, "My orders retrieved successfully", result));
        }

        [HttpPost("Shiped")]
        [Authorize(Roles = "Seller,Rider,Admin")]
        public async Task<IActionResult> MarkAsShipped(int orderId)
        {
            try
            {
                var updatedOrder = await _orderService.MarkOrderAsShippedAsync(orderId);
                return Ok(new { success = true, data = updatedOrder.Status });
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("~/api/orders/timeline/{orderId}")]
        [HttpGet("{orderId}/timeline")]
        [Authorize]
        public async Task<IActionResult> GetOrderTimeline(int orderId, CancellationToken ct)
        {
            var order = await _db.Orders
                .AsNoTracking()
                .Include(o => o.Seller)
                .FirstOrDefaultAsync(o => o.Id == orderId, ct);

            if (order == null)
                return NotFound(new ApiResponse<object>(false, "Order not found."));

            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (order.UserId != userId && order.RiderId != userId && order.Seller?.UserId != userId && !User.IsInRole("Admin"))
                return Forbid();

            string currentStep = order.Status switch
            {
                OrderStatus.StoreConfirmation or OrderStatus.Paid => "Confirmed",
                OrderStatus.StoreReady => order.RiderId != null ? "Picked" : "Confirmed",
                OrderStatus.OnTheWay => "Shipped",
                OrderStatus.Completed => "Delivered",
                _ => "Pending"
            };

            var events = new List<object>
            {
                new { time = order.OrderDate.ToLocalTime().ToString("dd MMM, hh:mm tt"), text = $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} placed with {order.Seller?.StoreName ?? "Store"}", status = "Confirmed" }
            };

            if (order.StoreReadyAt.HasValue || order.Status >= OrderStatus.StoreReady)
            {
                events.Add(new { time = (order.StoreReadyAt ?? order.OrderDate).ToLocalTime().ToString("dd MMM, hh:mm tt"), text = "Store packed your bag & marked Ready for Pickup", status = "Confirmed" });
            }

            if (!string.IsNullOrWhiteSpace(order.RiderName))
            {
                events.Add(new { time = (order.RiderAssignedAt ?? order.OrderDate).ToLocalTime().ToString("dd MMM, hh:mm tt"), text = $"Rider {order.RiderName} appointed to your order", status = "Picked" });
            }

            if (order.PickedUpAt.HasValue || order.Status >= OrderStatus.OnTheWay)
            {
                events.Add(new { time = (order.PickedUpAt ?? DateTime.UtcNow).ToLocalTime().ToString("dd MMM, hh:mm tt"), text = "Rider picked up package and is Out for Delivery", status = "Shipped" });
            }

            if (order.DeliveredAt.HasValue || order.Status == OrderStatus.Completed)
            {
                events.Add(new { time = (order.DeliveredAt ?? DateTime.UtcNow).ToLocalTime().ToString("dd MMM, hh:mm tt"), text = "Delivered cleanly at your doorstep", status = "Delivered" });
            }

            return Ok(new
            {
                success = true,
                data = new
                {
                    orderId = order.Id.ToString(),
                    currentStatus = currentStep,
                    deliveryPin = order.UserId == userId ? order.OtpCode : null,
                    storeName = order.Seller?.StoreName ?? "GroCart Store",
                    riderName = order.RiderName,
                    riderPhone = order.RiderPhone,
                    timeline = events
                }
            });
        }

        [HttpPost("verify-order-otp")]
        [Authorize(Roles = "Rider,Seller,Admin")]
        public async Task<IActionResult> VerifyOrderOtp([FromBody] VerifyOrderOtpRequest request)
        {
            bool verified = await _orderService.VerifyOtp(request.OrderId, request.OtpCode);
            return verified
                ? Ok(new { success = true, data = "OTP Verified" })
                : BadRequest(new { success = false, data = "Invalid or expired OTP" });
        }

        [HttpPost("resend-otp")]
        [Authorize(Roles = "Rider,Seller,Admin")]
        public async Task<IActionResult> VerifyOrderOtp([FromBody] int orderId)
        {
            bool ok = await _orderService.ResendOtp(orderId);
            return ok
                ? Ok(new { success = true, data = "Delivery PIN refreshed successfully" })
                : NotFound(new { success = false, data = "Order not found" });
        }

        [HttpPost("upload-photo")]
        [Authorize(Roles = "Rider,Admin")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadPhoto([FromForm] UploadPhotoRequest request)
        {
            if (request.Photo == null || request.Photo.Length == 0)
                return BadRequest(new { success = false, message = "No image uploaded." });

            var order = await _orderService.GetOrderByIdAsync(request.OrderId);
            if (order == null)
                return NotFound(new { success = false, message = "Order not found." });

            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!User.IsInRole("Admin") && order.RiderId != currentUserId)
                return Forbid();

            try
            {
                var fileName = $"{request.OrderId}_{DateTime.UtcNow:yyyyMMddHHmmss}";
                var imageUrl = await _orderService.UploadImageAsync(request.Photo, fileName);

                order.orderProofImageUrl = imageUrl;

                // ✅ Await this call properly
                await _orderService.UpdateOrderAsync(order);

                return Ok(new { success = true, data = "Image uploaded successfully." });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { success = false, message = ex.Message });
            }
        }


    }
}
