using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/auth")]
    public class AuthController : ControllerBase
    {
        private readonly IAuthService _authService;

        public AuthController(IAuthService authService)
        {
            _authService = authService;
        }

        [HttpPost("send-otp")]
        public async Task<IActionResult> SendOtp([FromBody] OtpRequest request)
        {
            await _authService.SendOtpAsync(request.PhoneNumber);
                    var response = new ApiResponse<object>(
               success: true,
               message: "OTP sent successfully"  
           );
            return Ok(response);
        }

        [HttpPost("verify-otp")]
        public async Task<IActionResult> VerifyOtp([FromBody] OtpVerificationRequest request)
        {
            try
            {
                var token = await _authService.VerifyOtpAsync(request.PhoneNumber, request.Otp);

                var response = new ApiResponse<object>(
              success: true,
              message: "Verify successful",
              data : token.ToString()

          );
                return Ok(response);
            }
            catch (UnauthorizedAccessException)
            {
                var response = new ApiResponse<object>(
               success: true,
               message: "Invalid or expired OTP"
           );
                return Unauthorized(response);
            }
        }
    }

}
