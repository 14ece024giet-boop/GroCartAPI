using GroCartAPI.Models.Constants;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    // Order references the chosen UserAddress (which references DeliveryPoint)
    public class Order
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; }

        public DateTime OrderDate { get; set; } = DateTime.UtcNow;

        public DateTime DeliveryDate { get; set; }

        public string DeliveryType { get; set; }

        public string CouponCode { get; set; }

        [Required]
        public int UserAddressId { get; set; }  // Link to user's address with room etc.

        [ForeignKey("UserAddressId")]
        public UserAddress UserAddress { get; set; }

        public decimal Subtotal { get; set; }

        public decimal Discount { get; set; }

        public decimal DeliveryFee { get; set; }

        public decimal TotalAmount { get; set; }

        public OrderStatus Status { get; set; } = OrderStatus.Pending;

        public List<OrderItem> OrderItems { get; set; }
    }


}
