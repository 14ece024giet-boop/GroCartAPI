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

        [Column(TypeName = "decimal(10,2)")]
        public decimal BaseDistanceKm { get; set; } = 2.00m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal PerKmFeeAfterBase { get; set; } = 6.00m;

        [Column(TypeName = "decimal(10,2)")]
        public decimal MaxDeliveryRadiusKm { get; set; } = 5.00m;

        [Column(TypeName = "decimal(10,2)")]
        public decimal RoadWindingFactor { get; set; } = 1.25m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal MinRiderPayout { get; set; } = 25.00m;

        [Column(TypeName = "decimal(5,2)")]
        public decimal DefaultProductCommissionPercent { get; set; } = 5.00m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal MaxRiderCodLimit { get; set; } = 2000.00m;

        public bool FreeOverBaseDistanceOnly { get; set; } = true;

        public bool ChargeRoundUpPerKm { get; set; } = true;

        public bool IsActive { get; set; } = true;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
