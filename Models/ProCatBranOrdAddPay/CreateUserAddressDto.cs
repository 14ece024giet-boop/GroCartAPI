namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class CreateUserAddressDto
    {
        public int DeliveryPointId { get; set; }
        public string? RecipientName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? RoomNumber { get; set; }
        public string? AdditionalInfo { get; set; }
    }
}
