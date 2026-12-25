namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Delivery
{
    public class DeliveryPointDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Address { get; set; }
        public string? PinCode { get; set; }
        public string? City { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public bool IsActive { get; set; } = true;
    }
}
