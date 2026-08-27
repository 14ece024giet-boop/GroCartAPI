using GroCartAPI.IService;

namespace GroCartAPI.Service
{
    /// <summary>
    /// Free, zero-dependency Mock OTP service for UAT and Production without paid Twilio subscriptions.
    /// </summary>
    public class MockOtpService : IOtpService
    {
        public Task SendOtpAsync(string phoneNumber)
        {
            Console.WriteLine($"[MockOtpService] OTP generated for {phoneNumber}. Any OTP (e.g. 1234) is accepted.");
            return Task.CompletedTask;
        }

        public Task<bool> VerifyOtpAsync(string phoneNumber, string code)
        {
            // Automatically approves any OTP entered by the user
            return Task.FromResult(true);
        }
    }
}

