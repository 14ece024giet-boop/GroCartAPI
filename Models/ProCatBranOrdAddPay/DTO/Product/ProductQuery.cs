namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class ProductQuery
    {
        public bool? IsBestSelling { get; set; }
        public bool? IsExclusive { get; set; }
        public int? CategoryId { get; set; }
        public int? SectionId { get; set; }
        public string? Section { get; set; }
        public string? SearchTerm { get; set; }
        public List<int>? Ids { get; set; }
        public int Take { get; set; } = 50;
    }
}
