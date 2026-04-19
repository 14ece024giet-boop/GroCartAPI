using GroCartAPI.Database;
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

        // Foreign Key to AspNetUsers
        [Required]
        [MaxLength(450)] // Matches IdentityUser.Id
        public string UserId { get; set; }

        // Navigation Property
        [ForeignKey(nameof(UserId))]
        public ApplicationUser User { get; set; }

        public DateTime OrderDate { get; set; } = DateTime.UtcNow;

        public string DeliveryType { get; set; }

        public string? CouponCode { get; set; }

        [Required]
        public int UserAddressId { get; set; }  // Link to user's address with room etc.

        [ForeignKey("UserAddressId")]
        public UserAddress UserAddress { get; set; }

        public decimal Subtotal { get; set; }

        public decimal Discount { get; set; }

        public decimal DeliveryFee { get; set; }

        public decimal TotalAmount { get; set; }

        public OrderStatus Status { get; set; } = OrderStatus.StoreConfirmation;

        public List<OrderItem> OrderItems { get; set; }

        public String? OrderQRCode { get; set; }
        public string? orderProofImageUrl { get; set; }
        public string? OtpCode { get; set; }
        public DateTime? OtpExpiresAt { get; set; }
        public bool OtpVerified { get; set; } = false;
        public int OtpAttempts { get; set; } = 0;
    }


}
