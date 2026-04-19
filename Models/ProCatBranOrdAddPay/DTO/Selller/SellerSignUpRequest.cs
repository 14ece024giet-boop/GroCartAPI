using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller
{
    public class SellerSignUpRequest
    {
        [Required]
        [Phone]
        public string PhoneNumber { get; set; } = string.Empty;


        [Required]
        public string Name { get; set; } = string.Empty;

        [Required]
        public string StoreName { get; set; } = string.Empty;

        public string? Description { get; set; }
        public string? Address { get; set; }
        public string? LogoUrl { get; set; }
    }
}
