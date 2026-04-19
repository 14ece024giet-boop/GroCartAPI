using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class DeliveryPointAddress
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Name { get; set; }  // e.g. "Block A", "Building 2"

        public string Address { get; set; }  // Optional extra info

        // ✅ Navigation property for UserAddresses
        public ICollection<UserAddress> UserAddresses { get; set; }
            = new List<UserAddress>();
    }
}
