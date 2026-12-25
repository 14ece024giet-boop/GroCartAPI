using GroCartAPI.Database;
using GroCartAPI.Models;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public interface IFlashSalePricingService
    {
        Task<(FlashSale? ActiveSale, Dictionary<int, FlashSaleProduct> DealsByProductId)> GetActiveDealMapAsync(
            IEnumerable<int> productIds, CancellationToken ct = default);

        Task ClaimFlashDealsAtomicAsync(
            FlashSale activeSale,
            Dictionary<int, FlashSaleProduct> dealsByProductId,
            string userId,
            IEnumerable<(int ProductId, int Quantity)> items,
            CancellationToken ct = default);

        Task RestoreFlashDealClaimsAsync(IEnumerable<OrderItem> orderItems, CancellationToken ct = default);
    }

    public class FlashSalePricingService : IFlashSalePricingService
    {
        private readonly ApplicationDbContext _db;

        public FlashSalePricingService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<(FlashSale? ActiveSale, Dictionary<int, FlashSaleProduct> DealsByProductId)> GetActiveDealMapAsync(
            IEnumerable<int> productIds, CancellationToken ct = default)
        {
            var ids = productIds.Distinct().ToList();
            if (ids.Count == 0)
                return (null, new Dictionary<int, FlashSaleProduct>());

            var now = DateTime.UtcNow;
            var liveSale = await _db.FlashSales
                .AsNoTracking()
                .Where(f => f.IsActive && f.StartTime <= now && f.EndTime > now)
                .OrderByDescending(f => f.CreatedAt)
                .FirstOrDefaultAsync(ct);

            if (liveSale == null)
                return (null, new Dictionary<int, FlashSaleProduct>());

            var deals = await _db.FlashSaleProducts
                .AsNoTracking()
                .Where(fsp => fsp.FlashSaleId == liveSale.Id && ids.Contains(fsp.ProductId))
                .ToDictionaryAsync(fsp => fsp.ProductId, ct);

            return (liveSale, deals);
        }

        public async Task ClaimFlashDealsAtomicAsync(
            FlashSale activeSale,
            Dictionary<int, FlashSaleProduct> dealsByProductId,
            string userId,
            IEnumerable<(int ProductId, int Quantity)> items,
            CancellationToken ct = default)
        {
            if (dealsByProductId.Count == 0) return;

            var grouped = items
                .GroupBy(i => i.ProductId)
                .Select(g => (ProductId: g.Key, Qty: g.Sum(x => x.Quantity)))
                .OrderBy(x => x.ProductId)
                .ToList();

            foreach (var (productId, qty) in grouped)
            {
                if (!dealsByProductId.TryGetValue(productId, out var fsp)) continue;

                if (fsp.MaxPerUser > 0)
                {
                    int priorBought = await _db.OrderItems
                        .AsNoTracking()
                        .Where(oi =>
                            oi.FlashSaleProductId == fsp.Id &&
                            oi.Order.UserId == userId &&
                            oi.Order.Status != OrderStatus.CanceledByUser &&
                            oi.Order.Status != OrderStatus.CanceledByStore &&
                            oi.Order.Status != OrderStatus.ReturnByUser)
                        .SumAsync(oi => (int?)oi.Quantity, ct) ?? 0;

                    if (priorBought + qty > fsp.MaxPerUser)
                    {
                        throw new InvalidOperationException(
                            $"'{activeSale.Title}' limit reached: max {fsp.MaxPerUser} per customer (already ordered {priorBought}).");
                    }
                }

                int claimed = await _db.FlashSaleProducts
                    .Where(fp => fp.Id == fsp.Id && (fp.AllocatedQuantity <= 0 || fp.SoldQuantity + qty <= fp.AllocatedQuantity))
                    .ExecuteUpdateAsync(s => s.SetProperty(fp => fp.SoldQuantity, fp => fp.SoldQuantity + qty), ct);

                if (claimed == 0)
                {
                    throw new InvalidOperationException($"'{activeSale.Title}' allocation is sold out for one of your items.");
                }
            }
        }

        public async Task RestoreFlashDealClaimsAsync(IEnumerable<OrderItem> orderItems, CancellationToken ct = default)
        {
            var grouped = orderItems
                .Where(oi => oi.FlashSaleProductId.HasValue && oi.Quantity > 0)
                .GroupBy(oi => oi.FlashSaleProductId!.Value)
                .Select(g => (FlashSaleProductId: g.Key, Qty: g.Sum(x => x.Quantity)))
                .OrderBy(x => x.FlashSaleProductId)
                .ToList();

            foreach (var (fspId, qty) in grouped)
            {
                await _db.FlashSaleProducts
                    .Where(fp => fp.Id == fspId)
                    .ExecuteUpdateAsync(
                        s => s.SetProperty(fp => fp.SoldQuantity, fp => fp.SoldQuantity >= qty ? fp.SoldQuantity - qty : 0),
                        ct);
            }
        }
    }
}
