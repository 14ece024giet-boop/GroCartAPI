using GroCartAPI.Database;
using GroCartAPI.Models;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public interface IWalletService
    {
        Task<Wallet> GetOrCreateWalletAsync(string userId, CancellationToken ct = default);
        Task<(bool Success, string? ErrorMessage)> ValidateFullWalletBalanceAsync(string userId, decimal requiredAmount, CancellationToken ct = default);
        Task DebitForSplitOrdersAsync(string userId, List<(int OrderId, string OrderNumber, decimal Amount)> orders, CancellationToken ct = default);
        Task RefundCancelledOrderAsync(Order order, string? actorUserId, CancellationToken ct = default);
        Task SettleDeliveredOrderAsync(Order order, DeliveryFeeConfig config, CancellationToken ct = default);
        Task<(bool Blocked, decimal CurrentCodCash, decimal Limit)> CheckRiderCodLimitAsync(string riderUserId, DeliveryFeeConfig config, CancellationToken ct = default);
        Task<Wallet> AdminAdjustWalletAsync(string targetUserId, decimal amount, string direction, string note, string adminUserId, CancellationToken ct = default);
        Task<Wallet> AdminSettleRiderCodAsync(string riderUserId, decimal amount, string note, string adminUserId, CancellationToken ct = default);
    }

    public class WalletService : IWalletService
    {
        private readonly ApplicationDbContext _db;

        public WalletService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<Wallet> GetOrCreateWalletAsync(string userId, CancellationToken ct = default)
        {
            var wallet = await _db.Wallets.FirstOrDefaultAsync(w => w.UserId == userId, ct);
            if (wallet != null) return wallet;

            wallet = new Wallet
            {
                UserId = userId,
                Balance = 0m,
                CodCashInHand = 0m,
                IsFrozen = false,
                UpdatedAt = DateTime.UtcNow
            };
            _db.Wallets.Add(wallet);
            await _db.SaveChangesAsync(ct);
            return wallet;
        }

        public async Task<(bool Success, string? ErrorMessage)> ValidateFullWalletBalanceAsync(
            string userId, decimal requiredAmount, CancellationToken ct = default)
        {
            var wallet = await GetOrCreateWalletAsync(userId, ct);
            if (wallet.IsFrozen)
                return (false, "Your wallet is currently frozen. Please contact support or pay via Cash/UPI on Delivery.");

            if (wallet.Balance < requiredAmount)
                return (false, $"Insufficient wallet balance (Available ₹{wallet.Balance:0.00}, Required ₹{requiredAmount:0.00}). Full wallet payment or full COD only.");

            return (true, null);
        }

        public async Task DebitForSplitOrdersAsync(
            string userId,
            List<(int OrderId, string OrderNumber, decimal Amount)> orders,
            CancellationToken ct = default)
        {
            var wallet = await GetOrCreateWalletAsync(userId, ct);
            decimal total = orders.Sum(o => o.Amount);
            if (wallet.Balance < total)
                throw new InvalidOperationException($"Insufficient wallet balance (Available ₹{wallet.Balance:0.00}, Required ₹{total:0.00}).");

            foreach (var item in orders)
            {
                if (item.Amount <= 0) continue;
                wallet.Balance -= item.Amount;
                wallet.UpdatedAt = DateTime.UtcNow;
                _db.WalletTransactions.Add(new WalletTransaction
                {
                    WalletId = wallet.Id,
                    OrderId = item.OrderId,
                    Category = "OrderPayment",
                    Direction = "Debit",
                    Amount = item.Amount,
                    BalanceAfter = wallet.Balance,
                    CodCashAfter = wallet.CodCashInHand,
                    Note = $"Full wallet payment for {item.OrderNumber}",
                    CreatedByUserId = userId,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _db.SaveChangesAsync(ct);
        }

        public async Task RefundCancelledOrderAsync(Order order, string? actorUserId, CancellationToken ct = default)
        {
            if (!string.Equals(order.DeliveryType, "Wallet", StringComparison.OrdinalIgnoreCase))
                return;

            bool alreadyRefunded = await _db.WalletTransactions
                .AnyAsync(t => t.OrderId == order.Id && t.Category == "Refund", ct);
            if (alreadyRefunded) return;

            var wallet = await GetOrCreateWalletAsync(order.UserId, ct);
            wallet.Balance += order.TotalAmount;
            wallet.UpdatedAt = DateTime.UtcNow;

            _db.WalletTransactions.Add(new WalletTransaction
            {
                WalletId = wallet.Id,
                OrderId = order.Id,
                Category = "Refund",
                Direction = "Credit",
                Amount = order.TotalAmount,
                BalanceAfter = wallet.Balance,
                CodCashAfter = wallet.CodCashInHand,
                Note = $"Full refund for cancelled Order #GC-{order.Id.ToString().PadLeft(5, '0')}",
                CreatedByUserId = actorUserId,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(ct);
        }

        public async Task SettleDeliveredOrderAsync(Order order, DeliveryFeeConfig config, CancellationToken ct = default)
        {
            if (order.IsSettledToWallets) return;

            // Load items + products + seller cleanly for product-level commission calculation
            var items = await _db.OrderItems
                .Include(oi => oi.Product)
                    .ThenInclude(p => p.MasterProduct)
                .Where(oi => oi.OrderId == order.Id)
                .ToListAsync(ct);

            decimal storeNet = Math.Max(0m, order.Subtotal - order.Discount);
            decimal totalCommission = 0m;

            if (storeNet > 0 && items.Count > 0)
            {
                decimal grossSum = order.Subtotal > 0 ? order.Subtotal : items.Sum(i => i.UnitPrice * i.Quantity);
                foreach (var oi in items)
                {
                    decimal itemGross = oi.UnitPrice * oi.Quantity;
                    decimal itemNetShare = grossSum > 0 ? itemGross * (storeNet / grossSum) : 0m;
                    decimal pct = oi.Product?.CommissionPercent
                        ?? oi.Product?.MasterProduct?.CommissionPercent
                        ?? config.DefaultProductCommissionPercent;
                    pct = Math.Clamp(pct, 0m, 100m);
                    totalCommission += Math.Round(itemNetShare * (pct / 100m), 2);
                }
                totalCommission = Math.Min(storeNet, Math.Round(totalCommission, 2));
            }

            decimal sellerEarning = Math.Max(0m, storeNet - totalCommission);
            order.PlatformCommission = totalCommission;
            order.SellerEarning = sellerEarning;
            order.IsSettledToWallets = true;

            string orderNum = $"GC-{order.Id.ToString().PadLeft(5, '0')}";

            // 1. Credit Seller Wallet (product-based commission deducted)
            if (order.SellerId.HasValue)
            {
                var seller = order.Seller ?? await _db.Sellers.AsNoTracking().FirstOrDefaultAsync(s => s.Id == order.SellerId.Value, ct);
                if (seller != null && !string.IsNullOrWhiteSpace(seller.UserId) && sellerEarning > 0)
                {
                    var sellerWallet = await GetOrCreateWalletAsync(seller.UserId, ct);
                    sellerWallet.Balance += sellerEarning;
                    sellerWallet.UpdatedAt = DateTime.UtcNow;

                    _db.WalletTransactions.Add(new WalletTransaction
                    {
                        WalletId = sellerWallet.Id,
                        OrderId = order.Id,
                        Category = "SellerEarning",
                        Direction = "Credit",
                        Amount = sellerEarning,
                        BalanceAfter = sellerWallet.Balance,
                        CodCashAfter = sellerWallet.CodCashInHand,
                        Note = $"#{orderNum} sale ₹{storeNet:0.00} minus ₹{totalCommission:0.00} commission",
                        CreatedByUserId = order.RiderId,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            // 2. Credit Rider Earning + Track COD Cash-in-Hand if COD
            if (!string.IsNullOrWhiteSpace(order.RiderId))
            {
                var riderWallet = await GetOrCreateWalletAsync(order.RiderId, ct);
                if (order.RiderPayout > 0)
                {
                    riderWallet.Balance += order.RiderPayout;
                    riderWallet.UpdatedAt = DateTime.UtcNow;
                    _db.WalletTransactions.Add(new WalletTransaction
                    {
                        WalletId = riderWallet.Id,
                        OrderId = order.Id,
                        Category = "RiderPayout",
                        Direction = "Credit",
                        Amount = order.RiderPayout,
                        BalanceAfter = riderWallet.Balance,
                        CodCashAfter = riderWallet.CodCashInHand,
                        Note = $"Delivery payout earned on #{orderNum}",
                        CreatedByUserId = order.RiderId,
                        CreatedAt = DateTime.UtcNow
                    });
                }

                bool isCod = !string.Equals(order.DeliveryType, "Wallet", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(order.DeliveryType, "Prepaid", StringComparison.OrdinalIgnoreCase)
                    && !string.Equals(order.DeliveryType, "Pickup", StringComparison.OrdinalIgnoreCase);

                if (isCod && order.TotalAmount > 0)
                {
                    riderWallet.CodCashInHand += order.TotalAmount;
                    riderWallet.UpdatedAt = DateTime.UtcNow;
                    _db.WalletTransactions.Add(new WalletTransaction
                    {
                        WalletId = riderWallet.Id,
                        OrderId = order.Id,
                        Category = "CodCollected",
                        Direction = "Info",
                        Amount = order.TotalAmount,
                        BalanceAfter = riderWallet.Balance,
                        CodCashAfter = riderWallet.CodCashInHand,
                        Note = $"COD cash collected on #{orderNum} (due to Admin)",
                        CreatedByUserId = order.RiderId,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            await _db.SaveChangesAsync(ct);
        }

        public async Task<(bool Blocked, decimal CurrentCodCash, decimal Limit)> CheckRiderCodLimitAsync(
            string riderUserId, DeliveryFeeConfig config, CancellationToken ct = default)
        {
            if (config.MaxRiderCodLimit <= 0)
                return (false, 0m, 0m);

            var wallet = await GetOrCreateWalletAsync(riderUserId, ct);
            bool blocked = wallet.CodCashInHand >= config.MaxRiderCodLimit;
            return (blocked, wallet.CodCashInHand, config.MaxRiderCodLimit);
        }

        public async Task<Wallet> AdminAdjustWalletAsync(
            string targetUserId,
            decimal amount,
            string direction,
            string note,
            string adminUserId,
            CancellationToken ct = default)
        {
            if (amount <= 0)
                throw new InvalidOperationException("Amount must be greater than zero.");

            var wallet = await GetOrCreateWalletAsync(targetUserId, ct);
            bool isCredit = string.Equals(direction, "Credit", StringComparison.OrdinalIgnoreCase);

            if (!isCredit && wallet.Balance < amount)
                throw new InvalidOperationException($"Cannot debit ₹{amount:0.00}; wallet balance is only ₹{wallet.Balance:0.00}.");

            wallet.Balance = isCredit ? wallet.Balance + amount : wallet.Balance - amount;
            wallet.UpdatedAt = DateTime.UtcNow;

            _db.WalletTransactions.Add(new WalletTransaction
            {
                WalletId = wallet.Id,
                Category = isCredit ? "AdminAdjustment" : "Withdrawal",
                Direction = isCredit ? "Credit" : "Debit",
                Amount = amount,
                BalanceAfter = wallet.Balance,
                CodCashAfter = wallet.CodCashInHand,
                Note = string.IsNullOrWhiteSpace(note)
                    ? (isCredit ? "Admin wallet credit" : "Payout settled / debit by Admin")
                    : note.Trim(),
                CreatedByUserId = adminUserId,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(ct);
            return wallet;
        }

        public async Task<Wallet> AdminSettleRiderCodAsync(
            string riderUserId,
            decimal amount,
            string note,
            string adminUserId,
            CancellationToken ct = default)
        {
            var wallet = await GetOrCreateWalletAsync(riderUserId, ct);
            decimal settleAmount = amount <= 0 ? wallet.CodCashInHand : Math.Min(amount, wallet.CodCashInHand);
            if (settleAmount <= 0)
                throw new InvalidOperationException("Rider has ₹0 COD cash-in-hand to settle.");

            wallet.CodCashInHand = Math.Max(0m, wallet.CodCashInHand - settleAmount);
            wallet.UpdatedAt = DateTime.UtcNow;

            _db.WalletTransactions.Add(new WalletTransaction
            {
                WalletId = wallet.Id,
                Category = "CodSettled",
                Direction = "Info",
                Amount = settleAmount,
                BalanceAfter = wallet.Balance,
                CodCashAfter = wallet.CodCashInHand,
                Note = string.IsNullOrWhiteSpace(note) ? $"COD cash settled with Admin (₹{settleAmount:0.00})" : note.Trim(),
                CreatedByUserId = adminUserId,
                CreatedAt = DateTime.UtcNow
            });

            await _db.SaveChangesAsync(ct);
            return wallet;
        }
    }
}
