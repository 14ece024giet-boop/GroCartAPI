namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CheckoutSummaryDto
    {
        public decimal Subtotal { get; set; }
        public decimal Discount { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal GrandTotal { get; set; }
    }
}
