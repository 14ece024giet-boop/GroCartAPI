
using System.ComponentModel.DataAnnotations;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class Basket
    {
        [Key]
        public int Id { get; set; }

        public string UserId { get; set; } 

        public List<BasketItem> Items { get; set; } = new List<BasketItem>();

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
