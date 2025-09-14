using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class BasketItem
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey(nameof(Basket))]
        public int BasketId { get; set; }
        public Basket Basket { get; set; }

        [ForeignKey(nameof(Product))]
        public int ProductId { get; set; }
        public Product Product { get; set; }

        public int Quantity { get; set; }
    }
}
