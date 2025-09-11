namespace GroCartAPI.IService
{
    public interface IAuthService
    {
        Task SendOtpAsync(string phoneNumber);
        Task<string> VerifyOtpAsync(string phoneNumber, string otp);
    }
}
