
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class Product
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string Title { get; set; }

        public string ImageUrl { get; set; }

        [Required]
        [ForeignKey("Category")]
        public int CategoryId { get; set; }
        public Category Category { get; set; }

        [Required]
        [ForeignKey("Brand")]
        public int BrandId { get; set; }
        public Brand Brand { get; set; }

        [Required]
        public decimal Price { get; set; }

        public decimal DiscountPrice { get; set; }

        public string UnitSize { get; set; }

        public string Description { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // -------- Section Flags --------
        public bool IsBestSelling { get; set; }
        public bool IsExclusive { get; set; }
        //public bool IsNewArrival { get; set; }
        //public bool IsFeatured { get; set; }
        //public bool IsRecommended { get; set; }

        //public bool IsFlashSale { get; set; }             // Flag for Flash Sale
        //public DateTime? FlashSaleEndTime { get; set; }   // Optional end time

        //public bool IsSubscriptionEligible { get; set; }  // For subscription use

        //// Future Extension
        //public double? AverageRating { get; set; }        // Optional, for "Top Rated"

        // Note: RecentlyViewed and FrequentlyBought are not stored here
    }
}
