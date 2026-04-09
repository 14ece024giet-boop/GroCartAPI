using GroCartAPI.Models;

namespace GroCartAPI.IService
{
    public interface IAuthService
    {
        Task RegisterUserAsync(RegisterUserRequest request);
        Task SendOtpAsync(string phoneNumber);
        Task<TokenResponseDto> VerifyOtpAsync(string phoneNumber, string otp);
        Task<bool> VerifyOtpForOrderDelivery(String phoneNumber, string otp);
        Task LogoutAsync(string refreshToken);  

    }
}
