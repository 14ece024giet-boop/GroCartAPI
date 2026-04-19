using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Account;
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

    [HttpPost("send-otp")]
    public async Task<IActionResult> SendOtp([FromBody] string phoneNumber)
    {
        //await _authService.SendOtpAsync(phoneNumber);
        return Ok("OTP sent");
    }

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterUserRequest request)
    {
        var result = await _authService.VerifyOtpAndRegisterAsync(request);
        return Ok(result);
    }

    [HttpPost("login-otp")]
    public async Task<IActionResult> Login(LoginOtpRequest request)
    {
        var result = await _authService.LoginWithOtpAsync(request);
        return Ok(result);
    }

    [HttpPost("logout")]
    public async Task<IActionResult> Logout(string refreshToken)
    {
        await _authService.LogoutAsync(refreshToken);
        return Ok("Logged out");
    }
}