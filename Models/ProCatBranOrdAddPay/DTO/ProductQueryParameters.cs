namespace GroCartAPI.Models.Common
{
    public class ProductQueryParameters
    {
        public bool? IsBestSelling { get; set; }
        public bool? IsExclusive { get; set; }
        public List<int>? Ids { get; set; }
        public int? CategoryId { get; set; }
        public int? BrandId { get; set; }
        public int? SellerId { get; set; }

        // Pagination
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 10;

        // Sorting
        public string? SortBy { get; set; }
        public bool IsDescending { get; set; } = false;
    }
}