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
    [Authorize]
    public class BasketController : ControllerBase
    {
        private readonly IBasketService _basketService;

        public BasketController(IBasketService basketService)
        {
            _basketService = basketService;
        }

        // GET: api/basket (Authenticated user)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetUserBasket()
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            var basket = await _basketService.GetBasketAsync(userId);
            if (basket == null || basket.BasketItems == null)
            {
                return Ok(new ApiResponse<List<object>>(true, "Basket is empty", new List<object>()));
            }

            var items = basket.BasketItems.Select(item => new
            {
                id = item.ProductId,
                name = item.Product?.Name ?? "Product",
                price = item.Product?.Price ?? 0,
                discountPrice = item.Product?.DiscountPrice > 0 ? item.Product.DiscountPrice : (item.Product?.Price ?? 0),
                imageUrl = item.Product?.ImageUrl ?? "",
                quantity = item.Quantity,
                unitSize = item.Product?.UnitSize ?? "",
                brandName = item.Product?.Brand?.Name ?? "",
                categoryName = item.Product?.Category?.Name ?? ""
            }).ToList();

            return Ok(new ApiResponse<object>(true, "Basket retrieved successfully", items));
        }

        // POST: api/basket/items (Authenticated user)
        [Authorize]
        [HttpPost("items")]
        public async Task<IActionResult> AddOrUpdateItemAuth([FromBody] BasketItemRequest request)
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            await _basketService.AddOrUpdateItemAsync(userId, request.ProductId, request.Quantity);
            return Ok(new ApiResponse<string>(true, "Cart updated successfully"));
        }

        // DELETE: api/basket/items/{productId} (Authenticated user)
        [Authorize]
        [HttpDelete("items/{productId}")]
        public async Task<IActionResult> RemoveItemAuth(int productId)
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            await _basketService.RemoveItemAsync(userId, productId);
            return Ok(new ApiResponse<string>(true, "Item removed successfully"));
        }

        // DELETE: api/basket (Authenticated user)
        [Authorize]
        [HttpDelete]
        public async Task<IActionResult> ClearBasketAuth()
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            await _basketService.ClearBasketAsync(userId);
            return Ok(new ApiResponse<string>(true, "Basket cleared successfully"));
        }

        // --- Parameterized Endpoints (for direct userId access) ---

        [HttpGet("{userId}")]
        public async Task<IActionResult> GetBasket(string userId)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            try
            {
                var basket = await _basketService.GetBasketAsync(userId);
                if (basket == null)
                    return NotFound(new ApiResponse<object>(false, "Basket not found."));

                return Ok(new ApiResponse<Basket>(true, "Basket retrieved successfully.", basket));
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
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            try
            {
                await _basketService.AddOrUpdateItemAsync(userId, request.ProductId, request.Quantity);
                return Ok(new ApiResponse<object>(true, "Item added/updated successfully."));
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
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            try
            {
                await _basketService.RemoveItemAsync(userId, productId);
                return Ok(new ApiResponse<object>(true, "Item removed successfully."));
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
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            try
            {
                await _basketService.ClearBasketAsync(userId);
                return Ok(new ApiResponse<object>(true, "Basket cleared successfully."));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to clear basket: {ex.Message}"));
            }
        }
    }
}
