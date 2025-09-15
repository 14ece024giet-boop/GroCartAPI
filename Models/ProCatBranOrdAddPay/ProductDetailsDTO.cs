namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class ProductDetailsDTO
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

        public bool IsBestSelling { get; set; }
        public bool IsExclusive { get; set; }
    }
}
