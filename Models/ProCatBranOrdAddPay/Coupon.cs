using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class Coupon
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string Code { get; set; }

        [Required]
        [Column(TypeName = "decimal(5,2)")]
        public decimal DiscountPercentage { get; set; }

        [Required]
        public DateTime StartDate { get; set; }

        [Required]
        public DateTime EndDate { get; set; }

        [Required]
        public bool IsActive { get; set; }

        // Nullable – if null, unlimited usage
        public int? MaxUsageCount { get; set; }

        [Required]
        public int UsageCount { get; set; } = 0;

        [Column(TypeName = "decimal(10,2)")]
        public decimal? MinimumOrderAmount { get; set; }
    }
}
