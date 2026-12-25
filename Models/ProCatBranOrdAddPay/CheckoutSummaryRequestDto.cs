namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CheckoutSummaryRequestDto
    {
        public List<CartItemDto> CartItems { get; set; } = new();
        public string? CouponCode { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public string? DeliveryType { get; set; }
        public int? DeliveryPointId { get; set; }
        public string? PinCode { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
    }

}
