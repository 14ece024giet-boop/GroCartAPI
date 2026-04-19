namespace GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller
{
    public class SellerResponseDto
    {
        public Guid Id { get; set; }
        public string StoreName { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string UserId { get; set; } = string.Empty;
        public bool IsApproved { get; set; }
        public DateTime? ApprovedAt { get; set; }
        public string? ApprovedBy { get; set; }
    }
}
