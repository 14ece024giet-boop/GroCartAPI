namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class StoreCheckoutBreakdownDto
    {
        public Guid SellerId { get; set; }
        public string StoreName { get; set; } = string.Empty;
        public string SectionName { get; set; } = "Grocery";
        public int ItemCount { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Discount { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal BaseDeliveryFee { get; set; }
        public decimal ExtraDistanceFee { get; set; }
        public decimal BaseDistanceKm { get; set; }
        public decimal DistanceKm { get; set; }
        public decimal MaxDeliveryRadiusKm { get; set; }
        public decimal PerKmFeeAfterBase { get; set; }
        public bool IsDeliverable { get; set; } = true;
        public string? RestrictionReason { get; set; }
        public string? LocalityName { get; set; }
        public string? PinCode { get; set; }
        public decimal FreeDeliveryThreshold { get; set; }
        public decimal FreeDeliveryRemaining { get; set; }
        public decimal StoreTotal { get; set; }
    }

    public class CheckoutSummaryDto
    {
        public decimal Subtotal { get; set; }
        public decimal Discount { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal GrandTotal { get; set; }
        public int StoreOrderCount { get; set; } = 1;
        public bool AllStoresDeliverable { get; set; } = true;
        public string? DeliveryRestrictionMessage { get; set; }
        public string? CustomerLocalityName { get; set; }
        public string? CustomerPinCode { get; set; }
        public List<StoreCheckoutBreakdownDto> StoreBreakdowns { get; set; } = new();
    }
}
