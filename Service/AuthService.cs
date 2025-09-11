using GroCartAPI.Helper;
using GroCartAPI.IService;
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
        private readonly JwtTokenHelper _jwtTokenHelper;

        public AuthService(IOtpService otpService , JwtTokenHelper jwtTokenHelper)
        {
            _otpService = otpService;
            _jwtTokenHelper = jwtTokenHelper;
        }

        public async Task   SendOtpAsync(string phoneNumber)
        {
            await _otpService.SendOtpAsync(phoneNumber);
        }

        public async Task<string> VerifyOtpAsync(string phoneNumber, string otp)
        {
            var isValid = await _otpService.VerifyOtpAsync(phoneNumber, otp);
            if (!isValid) throw new UnauthorizedAccessException();

            // generate JWT
            return _jwtTokenHelper.GenerateJwtToken(phoneNumber);
        }

       
    }


}
