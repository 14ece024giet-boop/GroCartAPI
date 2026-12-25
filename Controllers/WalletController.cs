using System.Security.Claims;
using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Controllers
{
    public class AdjustWalletRequest
    {
        public string UserId { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Direction { get; set; } = "Credit"; // Credit or Debit
        public string Note { get; set; } = string.Empty;
    }

    public class SettleCodRequest
    {
        public string RiderUserId { get; set; } = string.Empty;
        public decimal Amount { get; set; } // 0 = settle full CodCashInHand
        public string Note { get; set; } = string.Empty;
    }

    public class UpdateProductCommissionRequest
    {
        public int ProductId { get; set; }
        public decimal? CommissionPercent { get; set; } // null = fallback to global default
    }

    public class UpdateMasterProductCommissionRequest
    {
        public int MasterProductId { get; set; }
        public decimal? CommissionPercent { get; set; } // null = fallback to global default
    }

    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class WalletController : ControllerBase
    {
        private readonly IWalletService _walletService;
        private readonly IDeliveryService _deliveryService;
        private readonly ApplicationDbContext _db;
        private readonly UserManager<ApplicationUser> _userManager;

        public WalletController(
            IWalletService walletService,
            IDeliveryService deliveryService,
            ApplicationDbContext db,
            UserManager<ApplicationUser> userManager)
        {
            _walletService = walletService;
            _deliveryService = deliveryService;
            _db = db;
            _userManager = userManager;
        }

        [HttpGet("my-wallet")]
        public async Task<IActionResult> GetMyWallet(CancellationToken ct)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new { success = false, message = "User not authenticated." });

            var wallet = await _walletService.GetOrCreateWalletAsync(userId, ct);
            var config = await _deliveryService.GetDeliveryFeeConfigAsync();

            var txns = await _db.WalletTransactions
                .AsNoTracking()
                .Where(t => t.WalletId == wallet.Id)
                .OrderByDescending(t => t.CreatedAt)
                .Take(50)
                .Select(t => new
                {
                    t.Id,
                    t.OrderId,
                    orderNumber = t.OrderId.HasValue ? $"GC-{t.OrderId.Value.ToString().PadLeft(5, '0')}" : null,
                    t.Category,
                    t.Direction,
                    t.Amount,
                    t.BalanceAfter,
                    t.CodCashAfter,
                    t.Note,
                    t.CreatedAt
                })
                .ToListAsync(ct);

            bool isOverCodLimit = config.MaxRiderCodLimit > 0 && wallet.CodCashInHand >= config.MaxRiderCodLimit;

            return Ok(new
            {
                success = true,
                data = new
                {
                    balance = wallet.Balance,
                    codCashInHand = wallet.CodCashInHand,
                    maxRiderCodLimit = config.MaxRiderCodLimit,
                    isOverCodLimit,
                    defaultProductCommissionPercent = config.DefaultProductCommissionPercent,
                    isFrozen = wallet.IsFrozen,
                    updatedAt = wallet.UpdatedAt,
                    transactions = txns
                }
            });
        }

        [HttpGet("admin/summary")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> GetAdminFinanceSummary(CancellationToken ct)
        {
            var config = await _deliveryService.GetDeliveryFeeConfigAsync();
            var users = await _db.Users.AsNoTracking().ToListAsync(ct);
            var wallets = await _db.Wallets.AsNoTracking().ToDictionaryAsync(w => w.UserId, ct);
            var sellers = await _db.Sellers.AsNoTracking().ToDictionaryAsync(s => s.UserId, s => s.StoreName, ct);

            var rows = new List<object>();
            decimal totalBalanceLiability = 0m;
            decimal totalRiderCodHeld = 0m;

            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                wallets.TryGetValue(u.Id, out var w);
                sellers.TryGetValue(u.Id, out var storeName);
                decimal bal = w?.Balance ?? 0m;
                decimal cod = w?.CodCashInHand ?? 0m;
                totalBalanceLiability += bal;
                totalRiderCodHeld += cod;

                rows.Add(new
                {
                    userId = u.Id,
                    name = u.Name ?? u.UserName,
                    phoneNumber = u.PhoneNumber,
                    roles,
                    storeName,
                    balance = bal,
                    codCashInHand = cod,
                    isOverCodLimit = config.MaxRiderCodLimit > 0 && cod >= config.MaxRiderCodLimit,
                    isFrozen = w?.IsFrozen ?? false
                });
            }

            decimal totalPlatformCommission = await _db.Orders
                .AsNoTracking()
                .Where(o => o.IsSettledToWallets)
                .SumAsync(o => (decimal?)o.PlatformCommission, ct) ?? 0m;

            return Ok(new
            {
                success = true,
                data = new
                {
                    totalWalletLiability = totalBalanceLiability,
                    totalRiderCodHeld,
                    totalPlatformCommission,
                    maxRiderCodLimit = config.MaxRiderCodLimit,
                    defaultProductCommissionPercent = config.DefaultProductCommissionPercent,
                    wallets = rows
                }
            });
        }

        [HttpPost("admin/adjust")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AdminAdjustWallet([FromBody] AdjustWalletRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
                return BadRequest(new { success = false, message = "UserId is required." });

            try
            {
                string adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Admin";
                var updated = await _walletService.AdminAdjustWalletAsync(
                    request.UserId, request.Amount, request.Direction, request.Note, adminId, ct);

                return Ok(new
                {
                    success = true,
                    message = $"Wallet {(request.Direction.Equals("Debit", StringComparison.OrdinalIgnoreCase) ? "debited" : "credited")} ₹{request.Amount:0.00} cleanly.",
                    data = new { updated.Balance, updated.CodCashInHand }
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPost("admin/settle-cod")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> AdminSettleRiderCod([FromBody] SettleCodRequest request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.RiderUserId))
                return BadRequest(new { success = false, message = "RiderUserId is required." });

            try
            {
                string adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Admin";
                var updated = await _walletService.AdminSettleRiderCodAsync(
                    request.RiderUserId, request.Amount, request.Note, adminId, ct);

                return Ok(new
                {
                    success = true,
                    message = $"Rider COD cash settled! Remaining COD Cash-in-Hand: ₹{updated.CodCashInHand:0.00}.",
                    data = new { updated.Balance, updated.CodCashInHand }
                });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        private BadRequestObjectResult? ValidateCommissionPercent(decimal? pct)
        {
            if (pct.HasValue && (pct.Value < 0 || pct.Value > 100))
                return BadRequest(new { success = false, message = "CommissionPercent must be between 0 and 100." });
            return null;
        }

        [HttpPut("admin/product-commission")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateProductCommission([FromBody] UpdateProductCommissionRequest request, CancellationToken ct)
        {
            if (ValidateCommissionPercent(request.CommissionPercent) is { } bad) return bad;

            var product = await _db.Products.FirstOrDefaultAsync(p => p.Id == request.ProductId, ct);
            if (product == null)
                return NotFound(new { success = false, message = "Product not found." });

            product.CommissionPercent = request.CommissionPercent;
            await _db.SaveChangesAsync(ct);

            return Ok(new
            {
                success = true,
                message = request.CommissionPercent.HasValue
                    ? $"Commission for '{product.Name}' set to {request.CommissionPercent.Value:0.##}%."
                    : $"Commission for '{product.Name}' reset to fallback default."
            });
        }

        [HttpPut("admin/master-product-commission")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateMasterProductCommission([FromBody] UpdateMasterProductCommissionRequest request, CancellationToken ct)
        {
            if (ValidateCommissionPercent(request.CommissionPercent) is { } bad) return bad;

            var master = await _db.MasterProducts.FirstOrDefaultAsync(m => m.Id == request.MasterProductId, ct);
            if (master == null)
                return NotFound(new { success = false, message = "Master product not found." });

            master.CommissionPercent = request.CommissionPercent;
            await _db.SaveChangesAsync(ct);

            return Ok(new
            {
                success = true,
                message = request.CommissionPercent.HasValue
                    ? $"Master commission for '{master.Name}' set to {request.CommissionPercent.Value:0.##}% (applies to all sellers without store override)."
                    : $"Master commission for '{master.Name}' reset to global default."
            });
        }
    }
}
