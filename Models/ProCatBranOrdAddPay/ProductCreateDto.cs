using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class ProductCreateDto
    {
        [Required]
        public string Title { get; set; }

        public string ImageUrl { get; set; }

        [Required]
        public int CategoryId { get; set; }

        [Required]
        public int BrandId { get; set; }

        [Required]
        public decimal Price { get; set; }

        public decimal DiscountPrice { get; set; }

        public string UnitSize { get; set; }

        public string Description { get; set; }
    }

}
