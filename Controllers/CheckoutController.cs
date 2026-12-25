using System.Security.Claims;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CheckoutController : ControllerBase
    {
        private readonly ICheckoutService _checkoutService;
        public CheckoutController(ICheckoutService checkoutService)
        {
            _checkoutService = checkoutService;
        }
        [HttpPost("summary")]
        public async Task<IActionResult> GetCheckoutSummary([FromBody] CheckoutSummaryRequestDto request)
        {
            if (request == null || request.CartItems == null || !request.CartItems.Any())
            {
                return BadRequest(new ApiResponse<CheckoutSummaryDto>(false, "Cart items are required", null));
            }

            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var summary = await _checkoutService.CalculateSummaryAsync(request, userId);
            return Ok(new ApiResponse<CheckoutSummaryDto>(true, "Summary calculated", summary));
        }
    }
}
