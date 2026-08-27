using System;

namespace GroCartAPI.Models
{
    public class Banner
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string DiscountText { get; set; } = string.Empty;
        public string BadgeText { get; set; } = string.Empty;
        public string ButtonText { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public string BgColor { get; set; } = "#064E3B";
        public string AccentColor { get; set; } = "#FACC15";
        public string? TargetCategory { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

