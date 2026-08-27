namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product
{
    public class MarginAuditItemDto
    {
        public int ProductId { get; set; }
        public int? VariantId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string BrandName { get; set; } = string.Empty;
        public string UnitSize { get; set; } = string.Empty;
        public decimal CostPrice { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public decimal EffectiveSellingPrice { get; set; }
        public decimal ProfitAmountRupees { get; set; }
        public decimal ProfitMarginPercent { get; set; }
        public decimal MinMarginPercentFloor { get; set; }
        public string HealthStatus { get; set; } = "Healthy"; // Healthy | LowMarginWarning | BelowCostDanger
        public string HealthBadgeIcon { get; set; } = "🟢";   // 🟢 | 🟡 | 🔴
        public int StockQuantity { get; set; }
        public bool IsLowStock { get; set; }
        public bool ShowUrgencyBadge { get; set; }
    }

    public class UpdateProductPriceDto
    {
        public int ProductId { get; set; }
        public int? VariantId { get; set; }
        public decimal CostPrice { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
    }

    public class MarginAuditResponseDto
    {
        public int TotalItemsAudited { get; set; }
        public int HealthyCount { get; set; }
        public int LowMarginCount { get; set; }
        public int BelowCostCount { get; set; }
        public List<MarginAuditItemDto> Items { get; set; } = new();
    }

    public class BulkProductUploadDto
    {
        public string Title { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public int CategoryId { get; set; }
        public int BrandId { get; set; }
        public decimal CostPrice { get; set; }
        public decimal Price { get; set; }
        public decimal DiscountPrice { get; set; }
        public string? UnitSize { get; set; }
        public string? Description { get; set; }
        public int StockQuantity { get; set; } = 100;
        public bool IsBestSelling { get; set; }
        public bool IsExclusive { get; set; }
    }
}
