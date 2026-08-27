namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class ProductListItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string? ImageUrl { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public string? BrandName { get; set; }
        public string? UnitSize { get; set; }
        public string? CategoryName { get; set; }
    }
}
