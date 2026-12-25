namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller
{
    public class SellerSectionSummaryDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Slug { get; set; } = string.Empty;
    }

    public class SellerResponseDto
    {
        public Guid Id { get; set; }
        public string StoreName { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string UserId { get; set; } = string.Empty;
        public bool IsApproved { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? ApprovedBy { get; set; }
        public string? Address { get; set; }
        public string? PinCode { get; set; }
        public string? City { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public decimal? DeliveryRadiusKm { get; set; }
        public bool RestrictToAllowedZones { get; set; }
        public List<int> AllowedZoneIds { get; set; } = new();
        public List<SellerSectionSummaryDto> AllowedSections { get; set; } = new();
    }
}
