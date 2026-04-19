namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class DeliveryOrderDetailsDto
    {
        public int OrderId { get; set; }
        public DateTime OrderDate { get; set; }
        public string OrderStatus { get; set; }

        public RecipientDto Recipient { get; set; }
        public DeliveryAddressDto DeliveryAddress { get; set; }
        public List<ItemDto> Items { get; set; }
        public PaymentDto Payment { get; set; }

        // This could be the URL or raw data used to generate QR code
        public string QrCodeData { get; set; }
    }
}
