using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    /// <summary>
    /// Global Master Product Catalog (Option A)
    /// Admin-curated single source of truth for standard Indian FMCG items, barcodes, studio photos, and official MRPs.
    /// </summary>
    public class MasterProduct
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Barcode { get; set; }

        public string? ImageUrl { get; set; }
        public string? BackImageUrl { get; set; }

        [MaxLength(50)]
        public string? HsnCode { get; set; }

        [Required]
        [ForeignKey(nameof(Category))]
        public int CategoryId { get; set; }
        public Category? Category { get; set; }

        [Required]
        [ForeignKey(nameof(Brand))]
        public int BrandId { get; set; }
        public Brand? Brand { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? SuggestedMrp { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal? CommissionPercent { get; set; }

        [MaxLength(50)]
        public string? UnitSize { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        public bool IsApprovedByAdmin { get; set; } = true;

        [MaxLength(50)]
        public string VerificationStatus { get; set; } = "Verified"; // Verified, PartiallyVerified, NeedsOcr, Conflicting

        public double ConfidenceScore { get; set; } = 1.0;

        /// <summary>
        /// Field-by-field provenance record serialized as JSON
        /// </summary>
        public string? ProvenanceJson { get; set; }

        [MaxLength(200)]
        public string? Manufacturer { get; set; }

        [MaxLength(100)]
        public string? BatchNumber { get; set; }

        [MaxLength(50)]
        public string? MfgDate { get; set; }

        [MaxLength(50)]
        public string? ExpiryDate { get; set; }

        [MaxLength(1000)]
        public string? Ingredients { get; set; }

        [MaxLength(100)]
        public string? ImageSource { get; set; }

        [MaxLength(100)]
        public string? ImageLicense { get; set; }

        public DateTime? LastVerifiedAt { get; set; } = DateTime.UtcNow;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }

        // Navigation property for all seller store listings linked to this master product
        public ICollection<Product> SellerProducts { get; set; } = new List<Product>();
    }
}

