namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class ProductQuery
    {
        public bool? IsBestSelling { get; set; }
        public bool? IsExclusive { get; set; }
        public List<int>? Ids { get; set; }
    }
}
