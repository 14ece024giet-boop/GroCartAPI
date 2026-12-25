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

        [Column(TypeName = "decimal(5,2)")]
        public decimal? CommissionPercent { get; set; }

        // -------- Inventory --------
        public int StockQuantity { get; set; } = 100;
        public int ReorderThreshold { get; set; } = 5;

        // -------- Additional Details --------
        [MaxLength(50)]
        public string? Barcode { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? SuggestedMrp { get; set; }

        [MaxLength(50)]
        public string? UnitSize { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // -------- Master Product Relationship (Option A) --------
        [ForeignKey(nameof(MasterProduct))]
        public int? MasterProductId { get; set; }
        public MasterProduct? MasterProduct { get; set; }

        // -------- Grocery Shelf-Life & Batch Tracking --------
        [MaxLength(50)]
        public string? BatchNumber { get; set; }

        public DateTime? MfgDate { get; set; }

        public DateTime? ExpiryDate { get; set; }

        // -------- Master Catalog & Section Flags --------
        public bool IsMasterProduct { get; set; } = false;
        public bool IsApprovedByAdmin { get; set; } = true;
        public bool IsBestSelling { get; set; } = false;
        public bool IsExclusive { get; set; } = false;

        // -------- Variants --------
        public ICollection<ProductVariant> Variants { get; set; } = new List<ProductVariant>();
    }
}