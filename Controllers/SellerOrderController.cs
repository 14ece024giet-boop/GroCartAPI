using System.Security.Claims;
using GroCartAPI.Database;
using GroCartAPI.Models.Constants;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/seller/orders")]
    [Authorize(Roles = "Seller,Admin")]
    public class SellerOrderController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IOrderRealtimeService _realtime;

        public SellerOrderController(ApplicationDbContext db, IOrderRealtimeService realtime)
        {
            _db = db;
            _realtime = realtime;
        }

        /// <summary>
        /// Lists all split OrderIds belonging ONLY to the logged-in Seller's store.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetMyStoreOrders(CancellationToken ct)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new { success = false, message = "User not authorized" });

            var seller = await _db.Sellers.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
            if (seller == null)
                return Ok(new { success = true, data = Array.Empty<object>() });

            var orders = await _db.Orders
                .AsNoTracking()
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.User)
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.DeliveryPointAddress)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                .Where(o => o.SellerId == seller.Id)
                .OrderByDescending(o => o.OrderDate)
                .Select(o => new
                {
                    id = o.Id,
                    orderNumber = $"GC-{o.Id.ToString().PadLeft(5, '0')}",
                    orderDate = o.OrderDate,
                    status = o.Status,
                    statusText = o.Status.ToString(),
                    totalAmount = o.TotalAmount,
                    deliveryType = o.DeliveryType ?? "COD",
                    customerName = o.UserAddress != null && o.UserAddress.User != null ? o.UserAddress.User.Name : "Customer",
                    deliveryAddress = o.UserAddress != null && o.UserAddress.DeliveryPointAddress != null
                        ? $"Room {o.UserAddress.RoomNumber}, {o.UserAddress.DeliveryPointAddress.Name}"
                        : "Township Address",
                    riderId = o.RiderId,
                    riderName = o.RiderName,
                    riderPhone = o.RiderPhone,
                    items = o.OrderItems.Select(oi => new
                    {
                        productId = oi.ProductId,
                        name = oi.Product != null ? oi.Product.Name : "Product",
                        quantity = oi.Quantity,
                        unitPrice = oi.UnitPrice
                    }).ToList()
                })
                .ToListAsync(ct);

            return Ok(new { success = true, storeName = seller.StoreName, data = orders });
        }

        /// <summary>
        /// Seller finishes packing their Store OrderId and opens it to the Rider Pool (Status = StoreReady).
        /// </summary>
        [HttpPut("{orderId}/mark-ready")]
        public async Task<IActionResult> MarkStoreReady(int orderId, CancellationToken ct)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new { success = false, message = "User not authorized" });

            var seller = await _db.Sellers.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
            if (seller == null)
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "Seller account not found." });

            var order = await _db.Orders.FirstOrDefaultAsync(o => o.Id == orderId, ct);
            if (order == null)
                return NotFound(new { success = false, message = "Order not found." });

            if (order.SellerId != seller.Id && !User.IsInRole("Admin"))
                return StatusCode(StatusCodes.Status403Forbidden, new { success = false, message = "You can only pack orders for your own store." });

            if (order.Status is not (OrderStatus.StoreConfirmation or OrderStatus.Paid or OrderStatus.COD))
                return BadRequest(new { success = false, message = $"Cannot mark ready from status {order.Status}." });

            order.Status = OrderStatus.StoreReady;
            order.StoreReadyAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            await _realtime.NotifyOrderChangedAsync(
                order.Id,
                order.Status,
                order.UserId,
                order.SellerId,
                null,
                seller.StoreName,
                null,
                null,
                customerMessage: $"{seller.StoreName} packed #GC-{order.Id.ToString().PadLeft(5, '0')} & marked Ready for Rider!",
                sellerMessage: $"#GC-{order.Id.ToString().PadLeft(5, '0')} marked Ready for Pickup.",
                riderMessage: $"New pickup ready at {seller.StoreName} (#GC-{order.Id.ToString().PadLeft(5, '0')})!",
                broadcastToRidersPool: true);

            return Ok(new
            {
                success = true,
                message = $"Order #GC-{order.Id.ToString().PadLeft(5, '0')} marked Ready! Now visible to riders for pickup.",
                orderId = order.Id,
                status = order.Status.ToString()
            });
        }
    }
}
