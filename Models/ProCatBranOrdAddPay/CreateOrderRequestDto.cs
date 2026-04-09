namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CreateOrderRequestDto
    {
        public List<OrderItemDto> Items { get; set; }
        public string DeliveryType { get; set; }
        public string? CouponCode { get; set; }
        public int DeliveryPointId { get; set; }
        public string RecipientName { get; set; }
        public string RoomNumber { get; set; }
        public string AdditionalInfo { get; set; }
    }
}
