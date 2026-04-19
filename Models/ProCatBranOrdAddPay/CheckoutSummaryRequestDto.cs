namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CheckoutSummaryRequestDto
    {
        public List<CartItemDto> CartItems { get; set; }
        public string CouponCode { get; set; }
        public DateTime DeliveryDate { get; set; }
        public string DeliveryType { get; set; }
    }

}
