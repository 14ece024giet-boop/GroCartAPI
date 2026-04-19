using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Account;

namespace GroCartAPI.IService
{
    public interface IAuthService
    {
        // 🔹 Send OTP (for both register & login)
        Task SendOtpAsync(string phoneNumber);

        // 🔹 Register user with OTP verification
        Task<TokenResponseDto> VerifyOtpAndRegisterAsync(RegisterUserRequest request);

        // 🔹 Login using OTP
        Task<TokenResponseDto> LoginWithOtpAsync(LoginOtpRequest request);

        // 🔹 Logout (revoke refresh token)
        Task LogoutAsync(string refreshToken);
    }
}