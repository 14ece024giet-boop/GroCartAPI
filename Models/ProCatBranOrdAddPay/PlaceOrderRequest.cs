namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class PlaceOrderRequest
    {
        public string UserId { get; set; }

        public string Address { get; set; } // Optional: Shipping info

        public string PaymentMethod { get; set; } // Optional
    }
}
