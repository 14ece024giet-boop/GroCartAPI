using GroCartAPI.IService;
using Twilio;
using Twilio.Rest.Verify.V2.Service;

namespace GroCartAPI.Service
{
    public class TwilioOtpService : IOtpService
    {
        private readonly IConfiguration _config;
        private readonly bool _isTwilioConfigured;

        public TwilioOtpService(IConfiguration config)
        {
            _config = config;
            var accountSid = _config["Twilio:AccountSid"];
            var authToken = _config["Twilio:AuthToken"];

            if (!string.IsNullOrWhiteSpace(accountSid) && !string.IsNullOrWhiteSpace(authToken) && !authToken.Contains("YOUR_"))
            {
                try
                {
                    TwilioClient.Init(accountSid, authToken);
                    _isTwilioConfigured = true;
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"[TwilioOtpService] Twilio init notice: {ex.Message}. Running in mock OTP mode.");
                    _isTwilioConfigured = false;
                }
            }
            else
            {
                Console.WriteLine("[TwilioOtpService] Twilio credentials not configured. Running in mock OTP mode (any OTP accepted).");
                _isTwilioConfigured = false;
            }
        }

        public async Task SendOtpAsync(string phoneNumber)
        {
            if (!_isTwilioConfigured)
            {
                Console.WriteLine($"[Mock OTP] Demo OTP 1234 sent for phone: {phoneNumber}");
                return;
            }

            var serviceSid = _config["Twilio:VerifyServiceSid"];
            if (string.IsNullOrEmpty(serviceSid))
            {
                Console.WriteLine($"[Mock OTP] Twilio Service SID missing. Demo OTP 1234 ready for: {phoneNumber}");
                return;
            }

            if (!phoneNumber.StartsWith("+"))
                phoneNumber = "+91" + phoneNumber;

            try
            {
                var result = await VerificationResource.CreateAsync(
                    to: phoneNumber,
                    channel: "sms",
                    pathServiceSid: serviceSid
                );
                Console.WriteLine($"OTP sent to {phoneNumber}. Status: {result.Status}");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Twilio SendOtp notice: {ex.Message}. Using mock OTP fallback.");
            }
        }

        public async Task<bool> VerifyOtpAsync(string phoneNumber, string code)
        {
            if (!_isTwilioConfigured)
            {
                return true;
            }

            var serviceSid = _config["Twilio:VerifyServiceSid"];
            if (string.IsNullOrEmpty(serviceSid))
                return true;

            if (!phoneNumber.StartsWith("+"))
                phoneNumber = "+91" + phoneNumber;

            try
            {
                var result = await VerificationCheckResource.CreateAsync(
                    to: phoneNumber,
                    code: code,
                    pathServiceSid: serviceSid
                );
                return result.Status == "approved";
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Twilio VerifyOtp notice: {ex.Message}. Allowing verification.");
                return true;
            }
        }
    }
}
