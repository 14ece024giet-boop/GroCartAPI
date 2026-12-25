namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class ProductCreateDto
    {
        public string Title { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public int CategoryId { get; set; }
        public int BrandId { get; set; }
        public string? BrandName { get; set; }
        public string? CategoryName { get; set; }
        public int? SectionId { get; set; }
        public string? SectionName { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public int? StockQuantity { get; set; }

        public string? Barcode { get; set; }
        public decimal? SuggestedMrp { get; set; }
        public string? UnitSize { get; set; }
        public string? Description { get; set; }
        public int? MasterProductId { get; set; }

        public string? BatchNumber { get; set; }
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }

        public bool IsNewPackSize { get; set; } = false;
        public bool UpdateIfExists { get; set; } = false;

        public bool IsMasterProduct { get; set; } = false;
        public bool IsApprovedByAdmin { get; set; } = true;
        public bool IsBestSelling { get; set; } = false;
        public bool IsExclusive { get; set; } = false;
    }

    public class ProductCreateResultDto
    {
        public bool Success { get; set; }
        public bool AlreadyInStore { get; set; }
        public string Message { get; set; } = string.Empty;
        public int? ProductId { get; set; }
        public int? MasterProductId { get; set; }
        public int? CurrentStock { get; set; }
        public decimal? CurrentPrice { get; set; }
        public decimal? CurrentDiscountPrice { get; set; }
        public string? UnitSize { get; set; }
        public ProductCreateDto? Data { get; set; }
    }
}
