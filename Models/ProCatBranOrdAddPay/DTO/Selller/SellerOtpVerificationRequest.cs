using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller
{
    public class SellerOtpVerificationRequest : SellerSignUpRequest
    {
      
        [Required]
        public string Otp { get; set; } = string.Empty;

    }
}
