using GroCartAPI.IService;
using Twilio;
using Twilio.Rest.Verify.V2.Service;

namespace GroCartAPI.Service
{
    public class TwilioOtpService : IOtpService
    {
        private readonly IConfiguration _config;

        public TwilioOtpService(IConfiguration config)
        {
            _config = config;
            var accountSid = _config["Twilio:AccountSid"];
            var authToken = _config["Twilio:AuthToken"];

           
            if (string.IsNullOrEmpty(accountSid) || string.IsNullOrEmpty(authToken))
            {
                throw new Exception("Twilio credentials are missing. Check your configuration.");
            }
            TwilioClient.Init(accountSid, authToken);
        }

        public async Task SendOtpAsync(string phoneNumber)
        {
            var serviceSid = _config["Twilio:VerifyServiceSid"];

            if (string.IsNullOrEmpty(serviceSid))
                throw new Exception("Twilio Verify Service SID is missing from config.");

            // ✅ Ensure phone number is in E.164 format (example: India)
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
            catch (Twilio.Exceptions.ApiException apiEx)
            {
                Console.WriteLine($"Twilio API Error: {apiEx.Message} (Code: {apiEx.Code})");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
        }


        public async Task<bool> VerifyOtpAsync(string phoneNumber, string code)
        {
            var serviceSid = _config["Twilio:VerifyServiceSid"];
            if (string.IsNullOrEmpty(serviceSid))
                throw new Exception("Twilio Verify Service SID is missing from config.");

            // Ensure E.164 format
            if (!phoneNumber.StartsWith("+"))
                phoneNumber = "+91" + phoneNumber; // Adjust the country code as needed

            try
            {
                var result = await VerificationCheckResource.CreateAsync(
                    to: phoneNumber,
                    code: code,
                    pathServiceSid: serviceSid
                    
                );

                return result.Status == "approved";
            }
            catch (Twilio.Exceptions.ApiException apiEx)
            {
                Console.WriteLine($"Twilio API Error: {apiEx.Message} (Code: {apiEx.Code})");
                return false;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
                return false;
            }
        }

    }

}
