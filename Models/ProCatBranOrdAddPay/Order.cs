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

        // Multi-Store Auto-Split & Single-Rider Dispatch Fields
        [MaxLength(64)]
        public string? CheckoutBatchId { get; set; }

        public Guid? SellerId { get; set; }
        [ForeignKey(nameof(SellerId))]
        public Seller? Seller { get; set; }

        [MaxLength(450)]
        public string? RiderId { get; set; }

        [MaxLength(120)]
        public string? RiderName { get; set; }

        [MaxLength(32)]
        public string? RiderPhone { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal RiderPayout { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal PlatformCommission { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal SellerEarning { get; set; } = 0m;

        public bool IsSettledToWallets { get; set; } = false;

        public bool IsStockDeducted { get; set; } = false;

        [Column(TypeName = "decimal(10,2)")]
        public decimal? DistanceKm { get; set; }

        [MaxLength(12)]
        public string? DeliveryPinCode { get; set; }

        public DateTime? StoreReadyAt { get; set; }
        public DateTime? RiderAssignedAt { get; set; }
        public DateTime? PickedUpAt { get; set; }
        public DateTime? DeliveredAt { get; set; }

        public List<OrderItem> OrderItems { get; set; }

        public String? OrderQRCode { get; set; }
        public string? orderProofImageUrl { get; set; }
        public string? OtpCode { get; set; }
        public DateTime? OtpExpiresAt { get; set; }
        public bool OtpVerified { get; set; } = false;
        public int OtpAttempts { get; set; } = 0;
    }


}
