using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Account;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly IAuthService _authService;
    private readonly UserManager<ApplicationUser> _userManager;

    public AuthController(IAuthService authService, UserManager<ApplicationUser> userManager)
    {
        _authService = authService;
        _userManager = userManager;
    }

    [HttpPost("send-otp")]
    public async Task<IActionResult> SendOtp([FromBody] dynamic payload)
    {
        string phone = string.Empty;
        try
        {
            if (payload is Newtonsoft.Json.Linq.JObject jobj && jobj["PhoneNumber"] != null)
            {
                phone = jobj["PhoneNumber"]!.ToString();
            }
            else if (payload is System.Text.Json.JsonElement elem && elem.TryGetProperty("PhoneNumber", out var prop))
            {
                phone = prop.GetString() ?? string.Empty;
            }
            else
            {
                phone = payload?.ToString() ?? string.Empty;
            }
        }
        catch
        {
            phone = payload?.ToString() ?? string.Empty;
        }

        if (!string.IsNullOrWhiteSpace(phone))
        {
            await _authService.SendOtpAsync(phone);
        }

        return Ok(new ApiResponse<string>(true, "OTP sent successfully", "1234"));
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register([FromBody] RegisterUserRequest request)
    {
        var existingUser = _userManager.Users.FirstOrDefault(u => u.PhoneNumber == request.PhoneNumber);
        if (existingUser != null)
        {
            return Conflict(new ApiResponse<TokenResponseDto>(false, "An account already exists with this phone number. Please sign in instead."));
        }

        var result = await _authService.VerifyOtpAndRegisterAsync(request);
        return Ok(new ApiResponse<TokenResponseDto>(true, "User registered successfully", result));
    }

    [HttpPost("login-otp")]
    public async Task<IActionResult> Login([FromBody] LoginOtpRequest request)
    {
        var user = _userManager.Users.FirstOrDefault(u => u.PhoneNumber == request.PhoneNumber);
        if (user == null)
        {
            return NotFound(new ApiResponse<TokenResponseDto>(false, "No account found with this phone number. Please create an account first."));
        }

        var result = await _authService.LoginWithOtpAsync(request);
        return Ok(new ApiResponse<TokenResponseDto>(true, "Login successful", result));
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout([FromBody] string refreshToken)
    {
        await _authService.LogoutAsync(refreshToken);
        return Ok(new ApiResponse<string>(true, "Logged out successfully"));
    }
}