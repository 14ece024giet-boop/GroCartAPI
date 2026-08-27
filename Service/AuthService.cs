using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Account;
using Microsoft.AspNetCore.Identity;
using System.Security.Claims;

namespace GroCartAPI.Service
{
    public class AuthService : IAuthService
    {
        private readonly IOtpService _otpService;
        private readonly ITokenService _tokenService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public AuthService(
            IOtpService otpService,
            ITokenService tokenService,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IHttpContextAccessor httpContextAccessor)
        {
            _otpService = otpService;
            _tokenService = tokenService;
            _userManager = userManager;
            _roleManager = roleManager;
            _httpContextAccessor = httpContextAccessor;
        }

        // 🔹 Send OTP
        public async Task SendOtpAsync(string phoneNumber)
        {
            await _otpService.SendOtpAsync(phoneNumber);
        }

        // 🔹 Register + Verify OTP
        public async Task<TokenResponseDto> VerifyOtpAndRegisterAsync(RegisterUserRequest request)
        {
            var existingUser = _userManager.Users
                .FirstOrDefault(u => u.PhoneNumber == request.PhoneNumber);

            if (existingUser != null)
                throw new InvalidOperationException("An account already exists with this phone number. Please sign in instead.");

            var user = new ApplicationUser
            {
                UserName = request.PhoneNumber,
                Email = request.Email,
                PhoneNumber = request.PhoneNumber,
                Name = request.Name,
                IsPhoneVerified = true
            };

            IdentityResult result;
            if (!string.IsNullOrWhiteSpace(request.Password))
            {
                result = await _userManager.CreateAsync(user, request.Password);
            }
            else
            {
                result = await _userManager.CreateAsync(user);
            }

            if (!result.Succeeded)
                throw new Exception(string.Join(", ", result.Errors.Select(e => e.Description)));

            // 🟢 Auto-Ensure Role Exists in SQL DB before assigning
            string defaultRole = "Customer";
            if (!await _roleManager.RoleExistsAsync(defaultRole))
            {
                await _roleManager.CreateAsync(new IdentityRole(defaultRole));
            }

            await _userManager.AddToRoleAsync(user, defaultRole);

            return await GenerateTokensAsync(user);
        }

        // 🔹 Login with OTP
        public async Task<TokenResponseDto> LoginWithOtpAsync(LoginOtpRequest request)
        {
            var user = _userManager.Users
                .FirstOrDefault(u => u.PhoneNumber == request.PhoneNumber);

            if (user == null)
                throw new Exception("User not found");

            return await GenerateTokensAsync(user);
        }

        // 🔹 Generate Tokens
        private async Task<TokenResponseDto> GenerateTokensAsync(ApplicationUser user)
        {
            // 🔴 Step 1: Remove old sessions
            await _tokenService.RemoveUserRefreshTokensAsync(user.Id);

            // 🟢 Step 2: Generate new access token
            var accessToken = await _tokenService.GenerateAccessToken(user);

            var ip = _httpContextAccessor.HttpContext?.Connection?.RemoteIpAddress?.ToString() ?? "unknown";

            // 🟢 Step 3: Create new refresh token
            var refreshToken = _tokenService.GenerateRefreshToken(ip);
            refreshToken.UserId = user.Id;

            // 🟢 Step 4: Save
            await _tokenService.SaveRefreshTokenAsync(refreshToken);

            return new TokenResponseDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken.Token
            };
        }

        // 🔹 Logout
        public async Task LogoutAsync(string refreshToken)
        {
            await _tokenService.RevokeRefreshTokenAsync(refreshToken);
        }
    }
}