namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CreateOrderRequestDto
    {
        public List<OrderItemDto> Items { get; set; }
        public string? CouponCode { get; set; }
        public string DeliveryType { get; set; }
        public int UserAddressId { get; set; }
    }
}
