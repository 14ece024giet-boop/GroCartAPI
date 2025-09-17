namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class UserAddressDto
    {
        public int Id { get; set; }
        public string UserId { get; set; }
        public int DeliveryPointId { get; set; }
        public string DeliveryPointName { get; set; } // name of block/building
        public string RecipientName { get; set; }
        public string PhoneNumber { get; set; }
        public string RoomNumber { get; set; }
        public string AdditionalInfo { get; set; }
    }
}
