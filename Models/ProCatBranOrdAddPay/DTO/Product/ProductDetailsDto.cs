namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class ProductDetailsDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public string UnitSize { get; set; } = string.Empty;
        public string BrandName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public bool IsBestSelling { get; set; }
        public bool IsExclusive { get; set; }
        public int StockQuantity { get; set; }

        public List<ProductVariantDto> Variants { get; set; } = new();
    }
}
