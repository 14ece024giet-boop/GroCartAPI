using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    /// <summary>
    /// Maps which Sections (Grocery, Stationery, Sports, etc.) an Admin has allowed a specific Seller to sell in.
    /// </summary>
    public class SellerSection
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey(nameof(Seller))]
        public Guid SellerId { get; set; }
        public Seller? Seller { get; set; }

        [Required]
        [ForeignKey(nameof(Section))]
        public int SectionId { get; set; }
        public Section? Section { get; set; }

        public DateTime AllowedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(450)]
        public string? AllowedBy { get; set; }
    }
}
