using GroCartAPI.Database;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    // User-specific address info (room, phone, recipient name)
    public class UserAddress
    {
        [Key]
        public int Id { get; set; }

        // Link to AspNetUsers table
        [Required]
        [MaxLength(450)]
        public string UserId { get; set; }

        [ForeignKey(nameof(UserId))]
        public ApplicationUser User { get; set; }

        [Required]
        [MaxLength(50)]
        public string RoomNumber { get; set; }

        [MaxLength(12)]
        public string? PinCode { get; set; }

        public double? Latitude { get; set; }

        public double? Longitude { get; set; }

        // Link to DeliveryPointAddress
        [Required]
        public int DeliveryPointId { get; set; }

        [ForeignKey(nameof(DeliveryPointId))]
        public DeliveryPointAddress DeliveryPointAddress { get; set; }

        // Optional: Navigation property for related orders
        public ICollection<Order> Orders { get; set; } = new List<Order>();
    }
}