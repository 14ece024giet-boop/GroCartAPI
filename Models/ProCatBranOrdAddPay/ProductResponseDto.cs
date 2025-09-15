using Microsoft.AspNetCore.Http.HttpResults;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class ProductResponseDto
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string ImageUrl { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public string UnitSize { get; set; }
        public string Description { get; set; }

        public string CategoryName { get; set; }
        public string BrandName { get; set; }
        public int StockQuantity { get; set; }
        public bool IsAvailable => StockQuantity > 0;
        public string BrandDescription { get; set; }
        public string CategoryDescription { get; set; }

        public DateTime CreatedAt  { get; set; }



    }
}
