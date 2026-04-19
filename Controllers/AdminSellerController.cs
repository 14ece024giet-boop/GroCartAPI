using GroCartAPI.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/admin/sellers")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminSellerController : ControllerBase
    {
        private readonly ISellerService _sellerService;

        public AdminSellerController(ISellerService sellerService)
        {
            _sellerService = sellerService;
        }

        // 🔹 Get all pending sellers
        [HttpGet("pending")]
        public async Task<IActionResult> GetPendingSellers()
        {
            var sellers = await _sellerService.GetPendingSellersAsync();
            return Ok(sellers);
        }

        // 🔹 Approve a seller
        [HttpPut("approve/{sellerId}")]
        public async Task<IActionResult> ApproveSeller(Guid sellerId)
        {
            var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(adminId))
                return Unauthorized("Admin not authenticated.");

            var result = await _sellerService.ApproveSellerAsync(sellerId, adminId);

            if (!result)
                return NotFound("Seller not found.");

            return Ok(new { Message = "Seller approved successfully." });
        }
    }
}