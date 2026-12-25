namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class SplitOrderSummaryDto
    {
        public int OrderId { get; set; }
        public string OrderNumber { get; set; } = string.Empty;
        public string StoreName { get; set; } = string.Empty;
        public string SectionName { get; set; } = string.Empty;
        public decimal DeliveryFee { get; set; }
        public decimal TotalAmount { get; set; }
        public string? DeliveryPin { get; set; }
        public decimal? DistanceKm { get; set; }
        public string QRCodeUrl { get; set; } = string.Empty;
    }

    public class OrderResponseDto
    {
        public int OrderId { get; set; }
        public string QRCodeUrl { get; set; } = string.Empty;
        public string? CheckoutBatchId { get; set; }
        public int OrderCount { get; set; } = 1;
        public decimal CombinedDeliveryFee { get; set; }
        public decimal CombinedTotalAmount { get; set; }
        public List<SplitOrderSummaryDto> Orders { get; set; } = new();
    }
}
