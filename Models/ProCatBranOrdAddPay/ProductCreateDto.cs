using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class ProductCreateDto
    {
        [Required]
        public string Title { get; set; } = string.Empty;

        public string? ImageUrl { get; set; }

        [Required]
        public int CategoryId { get; set; }

        [Required]
        public int BrandId { get; set; }

        [Required]
        public decimal Price { get; set; }

        public decimal DiscountPrice { get; set; }

        public string? Barcode { get; set; }
        public decimal? SuggestedMrp { get; set; }

        public string? UnitSize { get; set; }

        public string? Description { get; set; }

        public bool IsMasterProduct { get; set; } = false;
        public bool IsApprovedByAdmin { get; set; } = true;
        public bool IsBestSelling { get; set; } = false;
        public bool IsExclusive { get; set; } = false;
    }
}