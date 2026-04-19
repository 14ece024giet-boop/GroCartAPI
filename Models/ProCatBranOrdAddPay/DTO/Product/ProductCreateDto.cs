namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class ProductCreateDto
    {
        public string Title { get; set; }
        public string? ImageUrl { get; set; }
        public int CategoryId { get; set; }
        public int BrandId { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }

        public string? UnitSize { get; set; }
        public string? Description { get; set; }

        public bool IsBestSelling { get; set; }
        public bool IsExclusive { get; set; }
    }
}
