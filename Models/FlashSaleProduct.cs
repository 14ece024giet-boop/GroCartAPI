using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Models
{
    public class FlashSaleProduct
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey(nameof(FlashSale))]
        public int FlashSaleId { get; set; }
        public FlashSale? FlashSale { get; set; }

        [Required]
        [ForeignKey(nameof(Product))]
        public int ProductId { get; set; }
        public Product? Product { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? DealPrice { get; set; }

        public int AllocatedQuantity { get; set; } = 50;

        public int SoldQuantity { get; set; } = 0;

        public int MaxPerUser { get; set; } = 1;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

