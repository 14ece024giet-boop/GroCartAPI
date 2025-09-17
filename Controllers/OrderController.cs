using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class OrderController : ControllerBase
    {
        private readonly IOrderService _orderService;

        public OrderController(IOrderService orderService)
        {
            _orderService = orderService;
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
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (userId == null) return Unauthorized();

            var response = await _orderService.PlaceOrderAsync(request, userId);

            return Ok(new { success = true, data = response });
        }
    }
}
