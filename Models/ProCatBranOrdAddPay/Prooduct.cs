using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class Product
    {
        [Key]
        public int Id { get; set; }

        // -------- Basic Information --------
        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        public string? ImageUrl { get; set; }

        // -------- Category Relationship --------
        [Required]
        [ForeignKey(nameof(Category))]
        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        // -------- Brand Relationship --------
        [Required]
        [ForeignKey(nameof(Brand))]
        public int BrandId { get; set; }
        public Brand? Brand { get; set; }

        // -------- Seller Relationship --------
        [Required]
        [ForeignKey(nameof(Seller))]
        public Guid SellerId { get; set; }
        public Seller? Seller { get; set; }

        // -------- Pricing & Safeguards --------
        [Column(TypeName = "decimal(18,2)")]
        public decimal CostPrice { get; set; }

        [Required]
        [Column(TypeName = "decimal(18,2)")]
        public decimal Price { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountPrice { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal? MinMarginPercent { get; set; }

        // -------- Inventory --------
        public int StockQuantity { get; set; } = 100;
        public int ReorderThreshold { get; set; } = 5;

        // -------- Additional Details --------
        [MaxLength(50)]
        public string? UnitSize { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // -------- Section Flags --------
        public bool IsBestSelling { get; set; } = false;
        public bool IsExclusive { get; set; } = false;

        // -------- Variants --------
        public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    }
}