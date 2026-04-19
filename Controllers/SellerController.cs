using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SellerController : ControllerBase
    {
        private readonly ISellerService _sellerService;

        public SellerController(ISellerService sellerService)
        {
            _sellerService = sellerService;
        }

        /// <summary>
        /// Step 1: Register seller and send OTP
        /// </summary>
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] SellerSignUpRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var message = await _sellerService.RegisterSellerAsync(request);
            return Ok(new ApiResponse<object>(true, message));
        }

        /// <summary>
        /// Step 2: Verify OTP and complete seller registration
        /// </summary>
        [HttpPost("verify-otp")]
        public async Task<IActionResult> VerifyOtp(
            [FromBody] SellerOtpVerificationRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var seller = await _sellerService.VerifySellerOtpAsync(
                request.PhoneNumber,
                request.Otp,
                request);

            return Ok(new ApiResponse<Seller>(
                true,
                "Seller registered successfully. Awaiting admin approval.",
                seller));
        }
    }
}