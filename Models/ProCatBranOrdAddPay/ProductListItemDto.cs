namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class ProductListItemDto
    {
        public int Id { get; set; }
        public string Title { get; set; }
        public string ImageUrl { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public string UnitSize { get; set; }
        public int Quantity { get; set; }
        public string ProductFeature { get; set; }

        public int DiscountPercentage => Price > 0 ? (int)Math.Round((Price - DiscountPrice) / Price * 100) : 0;
    }
}
