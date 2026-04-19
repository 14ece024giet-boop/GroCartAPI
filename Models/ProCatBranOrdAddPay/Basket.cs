
using GroCartAPI.Database;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class Basket
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)] // Matches AspNetUsers.Id
        public string UserId { get; set; }
        // Navigation property to ApplicationUser
        [ForeignKey(nameof(UserId))]
        public ApplicationUser User { get; set; }

        public List<BasketItem> BasketItems { get; set; } = new List<BasketItem>();

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
