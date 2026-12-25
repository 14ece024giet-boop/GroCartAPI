namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class ProductVariantDto
    {
        public int Id { get; set; }
        public string UnitSize { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public string SavingsBadge { get; set; } = string.Empty;
        public bool IsDefault { get; set; }
        public int StockQuantity { get; set; }
    }
}

