using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class Seller
    {
        [Key]
        public Guid Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        public string StoreName { get; set; } = string.Empty;

        public string? Description { get; set; }
        public string? Address { get; set; }

        [MaxLength(12)]
        public string? PinCode { get; set; }

        [MaxLength(80)]
        public string? City { get; set; }

        public double? Latitude { get; set; }
        public double? Longitude { get; set; }

        [Column(TypeName = "decimal(10,2)")]
        public decimal? DeliveryRadiusKm { get; set; }

        public bool RestrictToAllowedZones { get; set; } = false;

        public string? PhoneNumber { get; set; }
        public string? LogoUrl { get; set; }

        // Approval Details
        public bool IsApproved { get; set; } = false;
        public DateTime? ApprovedAt { get; set; }
        public string? ApprovedBy { get; set; }

        // Navigation Property
        public ICollection<Product>? Products { get; set; }
        public ICollection<SellerSection> AllowedSections { get; set; } = new List<SellerSection>();
        public ICollection<SellerDeliveryZone> AllowedZones { get; set; } = new List<SellerDeliveryZone>();
    }
}