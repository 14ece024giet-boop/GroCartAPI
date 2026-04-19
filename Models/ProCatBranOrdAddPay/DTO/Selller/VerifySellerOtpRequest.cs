using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller
{
    public class VerifySellerOtpRequest
    {
        [Required]
        [Phone]
        public string PhoneNumber { get; set; }

        [Required]
        public string Otp { get; set; }

        [Required]
        public string FullName { get; set; }

        [Required]
        public string Password { get; set; }

        [Required]
        public string StoreName { get; set; }

        public string? Description { get; set; }
        public string? Address { get; set; }
        public string? LogoUrl { get; set; }
    }
}
