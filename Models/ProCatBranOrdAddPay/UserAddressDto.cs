namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class UserAddressDto
    {
        public string UserName { get; set; }
        public string PhoneNumber { get; set; }
        public string RoomNumber { get; set; }
        public int DeliveryPointId { get; set; }
        public string DeliveryPointAddress { get; set; }
        public string? PinCode { get; set; }
        public string? City { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
    }
}
