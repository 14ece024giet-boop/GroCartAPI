using System;
using System.Collections.Generic;

namespace GroCartAPI.Models
{
    public class FlashSale
    {
        public int Id { get; set; }
        public string Title { get; set; } = "Super Saver Deals";
        public string BadgeText { get; set; } = "⚡ FLASH SALE";
        public DateTime StartTime { get; set; } = DateTime.UtcNow;
        public DateTime EndTime { get; set; } = DateTime.UtcNow.AddHours(6);
        public int ClaimedPercentage { get; set; } = 85;
        public decimal MinDiscountPercent { get; set; } = 15.00m;
        public int MaxItems { get; set; } = 10;
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation collection
        public ICollection<FlashSaleProduct> FlashSaleProducts { get; set; } = new List<FlashSaleProduct>();
    }
}
