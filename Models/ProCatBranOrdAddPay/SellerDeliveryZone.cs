using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class SellerDeliveryZone
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey(nameof(Seller))]
        public Guid SellerId { get; set; }
        public Seller? Seller { get; set; }

        [Required]
        [ForeignKey(nameof(DeliveryPointAddress))]
        public int DeliveryPointId { get; set; }
        public DeliveryPointAddress? DeliveryPointAddress { get; set; }

        public DateTime AllowedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(450)]
        public string? AllowedBy { get; set; }
    }
}
