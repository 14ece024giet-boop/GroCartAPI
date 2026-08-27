using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models
{
    public class DeliveryFeeConfig
    {
        [Key]
        public int Id { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal FreeDeliveryThreshold { get; set; } = 499.00m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal StandardDeliveryFee { get; set; } = 20.00m;

        public bool IsActive { get; set; } = true;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
