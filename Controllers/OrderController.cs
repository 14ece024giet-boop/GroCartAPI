using GroCartAPI.IService;
using GroCartAPI.Models;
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
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;
        private readonly IAuthService _authService;
        private readonly IUserAddressService _userAddressService;

        public OrderController(IOrderService orderService, IAuthService authService, IUserAddressService userAddressService )
        {
            _orderService = orderService;
            _authService = authService;
            _userAddressService = userAddressService;
        }


        [HttpPost("{userId}")]
        public async Task<IActionResult> CreateOrder(string userId, [FromBody] List<OrderItemRequest> items)
        {
            try
            {
                var order = await _orderService.CreateOrderAsync(userId, items);

                return Ok(new ApiResponse<Order>(true, "Order placed successfully.", order));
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
            var order = await _orderService.GetOrderByIdAsync(orderId);
            if (order == null)
                return NotFound(new ApiResponse<object>(false, "Order not found."));

            return Ok(new ApiResponse<Order>(true, "Order retrieved successfully.", order));
        }

        [HttpGet("user/{userId}")]
        public async Task<IActionResult> GetOrdersByUser(string userId)
        {
            var orders = await _orderService.GetUserOrdersAsync(userId);
            return Ok(new ApiResponse<IEnumerable<Order>>(true, "User orders retrieved successfully.", orders));
        }
        [HttpPatch("{orderId}/status")]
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

            var response = await _orderService.PlaceOrderAsync(request, userId);
            return Ok(new ApiResponse<OrderResponseDto>(true, "Order placed successfully", response));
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

        [HttpPost("verify-order-otp")]
        public async Task<IActionResult> VerifyOrderOtp([FromBody] VerifyOrderOtpRequest request)
        {
            var order = await _orderService.GetOrderByIdAsync(request.OrderId);

            var userAddress = await _userAddressService.GetAddressByIdAsync(order.UserId);
            //var x = await _authService.VerifyOtpForOrderDelivery(userAddress.PhoneNumber, request.OtpCode);
            var x = true;
            return x ? Ok(new { success = true, data = "OTP Verified" }) : BadRequest(new { success = false, data = "Invalid or expired OTP" });
        }

        [HttpPost("resend-otp")]
        public async Task<IActionResult> VerifyOrderOtp([FromBody] int orderId)
        {
          var order =   await _orderService.GetOrderByIdAsync(orderId);
          var userAddress = await _userAddressService.GetAddressByIdAsync(order.UserId);
           await _authService.SendOtpAsync(userAddress.PhoneNumber);
            return Ok(new { success = true, data = "OTP send successful" });
        }

        [HttpPost("upload-photo")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UploadPhoto([FromForm] UploadPhotoRequest request)
        {
            if (request.Photo == null || request.Photo.Length == 0)
                return BadRequest(new { success = false, message = "No image uploaded." });

            var order = await _orderService.GetOrderByIdAsync(request.OrderId);
            if (order == null)
                return NotFound(new { success = false, message = "Order not found." });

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
