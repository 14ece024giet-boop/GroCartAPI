namespace GroCartAPI.Utility.StaticClass
{
    public static class GeneralOTP
    {
        public static string GenerateOtp()
        {
            var random = new Random();
            return random.Next(100000, 999999).ToString(); // Generates 6-digit OTP
        }
    }

}
