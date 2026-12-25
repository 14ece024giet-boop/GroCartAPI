using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    /// <summary>
    /// Top-level business vertical / service section (e.g., Grocery, Stationery, Sports, Electronics, Pharmacy).
    /// Categories belong to a Section, and Admin controls which Sections each Seller partner is allowed to sell in.
    /// </summary>
    public class Section
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(80)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [MaxLength(80)]
        public string Slug { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? Description { get; set; }

        [MaxLength(60)]
        public string? IconName { get; set; }

        public int DisplayOrder { get; set; } = 1;

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Navigation properties
        public ICollection<Category> Categories { get; set; } = new List<Category>();
        public ICollection<SellerSection> SellerSections { get; set; } = new List<SellerSection>();
    }
}
