using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;

    public AuthController(IAuthService authService)
    {
        _authService = authService;
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterUserRequest request)
    {
        try
        {
            await _authService.RegisterUserAsync(request);

            return Ok(new ApiResponse<object>(true, "User registered successfully. OTP sent to phone."));
        }
        catch (Exception ex)
        {
            return BadRequest(new ApiResponse<object>(false, $"Registration failed: {ex.Message}"));
        }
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
            var tokenResponse = await _authService.VerifyOtpAsync(request.PhoneNumber, request.Otp);

            var response = new ApiResponse<TokenResponseDto>(
                success: true,
                message: "Verify successful",
                data: tokenResponse
            );

            return Ok(response);
        }
        catch (UnauthorizedAccessException)
        {
            var response = new ApiResponse<object>(
               success: false,
               message: "Invalid or expired OTP"
           );
            return Unauthorized(response);
        }
        catch (Exception ex)
        {
            var response = new ApiResponse<object>(
               success: false,
               message: $"Something went wrong: {ex.Message}"
            );
            return StatusCode(StatusCodes.Status500InternalServerError, response);
        }
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] string refreshToken)
    {
        try
        {
            await _authService.LogoutAsync(refreshToken);

            var response = new ApiResponse<object>(
                success: true,
                message: "Logout successful"
            );

            return Ok(response);
        }
        catch (Exception ex)
        {
            var response = new ApiResponse<object>(
                success: false,
                message: $"Logout failed: {ex.Message}"
            );
            return StatusCode(StatusCodes.Status500InternalServerError, response);
        }
    }
}
