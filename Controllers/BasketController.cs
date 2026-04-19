using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class BasketController : ControllerBase
    {
        private readonly IBasketService _basketService;

        public BasketController(IBasketService basketService)
        {
            _basketService = basketService;
        }

        [HttpGet("{userId}")]
        public async Task<IActionResult> GetBasket(string userId)
        {
            try
            {
                var basket = await _basketService.GetBasketAsync(userId);
                if (basket == null)
                    return NotFound(new ApiResponse<object>(false, "Basket not found."));

                var response = new ApiResponse<Basket>(
                    success: true,
                    message: "Basket retrieved successfully.",
                    data: basket
                );
                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Error retrieving basket: {ex.Message}"));
            }
        }

        [HttpPost("{userId}/items")]
        public async Task<IActionResult> AddOrUpdateItem(string userId, [FromBody] BasketItemRequest request)
        {
            try
            {
                await _basketService.AddOrUpdateItemAsync(userId, request.ProductId, request.Quantity);

                var response = new ApiResponse<object>(
                    success: true,
                    message: "Item added/updated successfully."
                );
                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to add/update item: {ex.Message}"));
            }
        }

        [HttpDelete("{userId}/items/{productId}")]
        public async Task<IActionResult> RemoveItem(string userId, int productId)
        {
            try
            {
                await _basketService.RemoveItemAsync(userId, productId);

                var response = new ApiResponse<object>(
                    success: true,
                    message: "Item removed successfully."
                );
                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to remove item: {ex.Message}"));
            }
        }

        [HttpDelete("{userId}")]
        public async Task<IActionResult> ClearBasket(string userId)
        {
            try
            {
                await _basketService.ClearBasketAsync(userId);

                var response = new ApiResponse<object>(
                    success: true,
                    message: "Basket cleared successfully."
                );
                return Ok(response);
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to clear basket: {ex.Message}"));
            }
        }
    }
}
