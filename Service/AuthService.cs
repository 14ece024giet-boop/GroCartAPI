using GroCartAPI.Database;
using GroCartAPI.Helper;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

namespace GroCartAPI.Service
{
    public class AuthService : IAuthService
    {
        private readonly IOtpService _otpService;
        private readonly ITokenService _tokenService;  // Inject TokenService here
        private readonly IUserRepository _userRepository; // to fetch user info by phone
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IPasswordHasher<ApplicationUser> _passwordHasher;

        public AuthService(IOtpService otpService,
                            ITokenService tokenService,
                            IUserRepository userRepository,
                            IHttpContextAccessor httpContextAccessor ,
                           IPasswordHasher<ApplicationUser> passwordHasher)
        {
            _otpService = otpService;
            _tokenService = tokenService;
            _userRepository = userRepository;
            _httpContextAccessor = httpContextAccessor;
            _passwordHasher = passwordHasher;      
        }

        public async Task RegisterUserAsync(RegisterUserRequest request)
        {
            // Check if user exists
            var existingUser = await _userRepository.GetByPhoneNumberAsync(request.PhoneNumber);
            if (existingUser != null) throw new Exception("User with this phone number already exists");

            existingUser = await _userRepository.GetByEmailAsync(request.Email);
            if (existingUser != null) throw new Exception("User with this email already exists");

            var user = new ApplicationUser
            {
                UserName = request.Email,
                Email = request.Email,
                PhoneNumber = request.PhoneNumber,
                Name = request.Name,
                IsPhoneVerified = false
            };

            user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);

            await _userRepository.CreateAsync(user);
            await _userRepository.SaveChangesAsync();

            // Send OTP to phone number
            await _otpService.SendOtpAsync(request.PhoneNumber);
        }

        public async Task SendOtpAsync(string phoneNumber)
        {
            await _otpService.SendOtpAsync(phoneNumber);
        }

        public async Task<TokenResponseDto> VerifyOtpAsync(string phoneNumber, string otp)
        {
            var isValid = await _otpService.VerifyOtpAsync(phoneNumber, otp);
            if (!isValid) throw new UnauthorizedAccessException();

            // Get user by phone number
            var user = await _userRepository.GetByPhoneNumberAsync(phoneNumber);
            if (user == null) throw new UnauthorizedAccessException("User not found.");

            // Generate tokens
            var accessToken = _tokenService.GenerateAccessToken(user);

            // Get IP Address for refresh token
            var ipAddress = _httpContextAccessor.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var refreshToken = _tokenService.GenerateRefreshToken(ipAddress);

            // Link refresh token with user
            refreshToken.UserId = user.Id;

            // Save refresh token to DB
            await _tokenService.SaveRefreshTokenAsync(refreshToken);

            return new TokenResponseDto
            {
                AccessToken = accessToken,
                RefreshToken = refreshToken.Token
            };
        }

        public async Task LogoutAsync(string refreshToken)
        {
            await _tokenService.RevokeRefreshTokenAsync(refreshToken);
        }

        public async Task<bool> VerifyOtpForOrderDelivery(string phoneNumber, string otp)
        {
            var isValid = await _otpService.VerifyOtpAsync(phoneNumber, otp);
            return  isValid? isValid: false;
        }
    }


}
