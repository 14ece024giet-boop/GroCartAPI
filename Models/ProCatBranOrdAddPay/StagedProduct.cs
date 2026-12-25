using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    [Table("StagedProducts")]
    public class StagedProduct
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(300)]
        public string RawName { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? Barcode { get; set; }

        [MaxLength(300)]
        public string? ResolvedTitle { get; set; }

        [MaxLength(150)]
        public string? BrandName { get; set; }

        [MaxLength(150)]
        public string? CategoryName { get; set; }

        [MaxLength(50)]
        public string? UnitSize { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? SuggestedMrp { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? CostPrice { get; set; }

        [MaxLength(1000)]
        public string? ImageUrl { get; set; }

        [MaxLength(1000)]
        public string? Description { get; set; }

        [MaxLength(100)]
        public string? Source { get; set; }

        [Required]
        [MaxLength(50)]
        public string Status { get; set; } = "Pending"; // Pending, Enriched, Approved, Skipped

        public int RowNumber { get; set; }

        public int? MasterProductId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? EnrichedAt { get; set; }

        public DateTime? ApprovedAt { get; set; }
    }
}

