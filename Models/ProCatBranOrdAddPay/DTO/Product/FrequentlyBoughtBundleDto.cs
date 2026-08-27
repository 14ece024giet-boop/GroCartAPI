namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class FrequentlyBoughtBundleDto
    {
        public ProductListItemDto MainProduct { get; set; } = null!;
        public List<ProductListItemDto> BundleItems { get; set; } = new();
        public decimal TotalOriginalPrice { get; set; }
        public decimal TotalBundlePrice { get; set; }
        public decimal TotalSavings { get; set; }
    }
}

