using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class DeliveryPointAddress
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; }  // e.g. "Block A", "Sector 4", "Bank More"

        public string Address { get; set; }  // Optional extra info

        [MaxLength(12)]
        public string? PinCode { get; set; }

        [MaxLength(80)]
        public string? City { get; set; }

        public double? Latitude { get; set; }

        public double? Longitude { get; set; }

        public bool IsActive { get; set; } = true;

        // ✅ Navigation property for UserAddresses
        public ICollection<UserAddress> UserAddresses { get; set; }
            = new List<UserAddress>();

        public ICollection<SellerDeliveryZone> SellerZones { get; set; }
            = new List<SellerDeliveryZone>();
    }
}
