using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class WishlistController : ControllerBase
    {
        private readonly IWishlistService _wishlistService;

        public WishlistController(IWishlistService wishlistService)
        {
            _wishlistService = wishlistService;
        }

        // GET: api/Wishlist (Authenticated resident)
        [Authorize]
        [HttpGet]
        public async Task<IActionResult> GetUserWishlist()
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            var items = await _wishlistService.GetWishlistAsync(userId);
            return Ok(new ApiResponse<List<ProductListItemDto>>(true, "Wishlist retrieved successfully", items));
        }

        // POST: api/Wishlist/{productId} (Toggles favorite status)
        [Authorize]
        [HttpPost("{productId}")]
        public async Task<IActionResult> ToggleWishlist(int productId)
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            bool isAdded = await _wishlistService.ToggleWishlistAsync(userId, productId);
            string message = isAdded ? "Product added to wishlist" : "Product removed from wishlist";

            return Ok(new ApiResponse<object>(true, message, new { isAdded, productId }));
        }

        // DELETE: api/Wishlist/{productId}
        [Authorize]
        [HttpDelete("{productId}")]
        public async Task<IActionResult> RemoveFromWishlist(int productId)
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            await _wishlistService.RemoveFromWishlistAsync(userId, productId);
            return Ok(new ApiResponse<string>(true, "Product removed from wishlist"));
        }
    }
}

