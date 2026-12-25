using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using GroCartAPI.Database;

namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class Wallet
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [ForeignKey(nameof(UserId))]
        public ApplicationUser? User { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Balance { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal CodCashInHand { get; set; } = 0m;

        public bool IsFrozen { get; set; } = false;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<WalletTransaction> Transactions { get; set; } = new List<WalletTransaction>();
    }

    public class WalletTransaction
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey(nameof(Wallet))]
        public int WalletId { get; set; }
        public Wallet? Wallet { get; set; }

        public int? OrderId { get; set; }

        [Required]
        [MaxLength(40)]
        public string Category { get; set; } = string.Empty; // OrderPayment, Refund, SellerEarning, Commission, RiderPayout, CodCollected, CodSettled, Withdrawal, AdminAdjustment

        [Required]
        [MaxLength(16)]
        public string Direction { get; set; } = "Credit"; // Credit, Debit, Info

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal BalanceAfter { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CodCashAfter { get; set; }

        [MaxLength(300)]
        public string? Note { get; set; }

        [MaxLength(450)]
        public string? CreatedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
