using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Utility.StaticClass;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using System.IO;
using System.Security.Cryptography;
using System.Text;

namespace GroCartAPI.Repository
{
    public class OrderRepository : IOrderRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly IAuthService _authService;

        public OrderRepository(ApplicationDbContext context , IAuthService authService)
        {
            _context = context;
            _authService = authService;
        }

        public async Task AddOrderAsync(Order order)
        {
            try
            {
                // Save order first to generate Id
                await _context.Orders.AddAsync(order);
                await _context.SaveChangesAsync();

                // Encrypt order ID
                string encryptedOrderId = CryptoHelper.EncryptString(order.Id.ToString());

                // Generate QR code image base64 string
                string qrCodeBase64 = GenerateQRCodeBase64(encryptedOrderId);

                // Save QR code to order entity
                order.OrderQRCode = qrCodeBase64;

                // Update order with QR code and save changes
                _context.Orders.Update(order);
                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error saving order: {ex.Message}");
                throw;
            }
        }


        public async Task<Order> GetOrderByIdAsync(int orderId)
        {
            return await _context.Orders
                .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
                .FirstOrDefaultAsync(o => o.Id == orderId);
        }

        public async Task<Order> GetOrderDetailsWithDeliveryAsync(int orderId)
        {
            var order = await _context.Orders
                .Include(o => o.Seller)
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.User)
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.DeliveryPointAddress)
                .Include(o => o.OrderItems)
                    .ThenInclude(oi => oi.Product)
                        .ThenInclude(p => p.Category)
                            .ThenInclude(c => c!.Section)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            return order;
        }

        public async Task<IEnumerable<Order>> GetOrdersByUserIdAsync(string userId)
        {
            return await _context.Orders
                .Where(o => o.UserId == userId)
                .Include(o => o.Seller)
                .Include(o => o.OrderItems)
                .ThenInclude(i => i.Product)
                .OrderByDescending(o => o.OrderDate)
                .ToListAsync();
        }

        public async Task<(List<Order> Orders, int TotalCount)> GetMyOrdersFilteredAsync(string userId, string? status, int page, int pageSize)
        {
            var query = _context.Orders
                .Where(o => o.UserId == userId)
                .Include(o => o.Seller)
                .Include(o => o.UserAddress)
                    .ThenInclude(ua => ua.DeliveryPointAddress)
                .Include(o => o.OrderItems)
                    .ThenInclude(i => i.Product)
                        .ThenInclude(p => p.Category)
                            .ThenInclude(c => c!.Section)
                .AsQueryable();

            if (!string.IsNullOrEmpty(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                var normStatus = status.ToLower().Trim();
                if (normStatus == "ongoing" || normStatus == "active")
                {
                    query = query.Where(o => o.Status == OrderStatus.StoreConfirmation ||
                                             o.Status == OrderStatus.StoreReady ||
                                             o.Status == OrderStatus.OnTheWay);
                }
                else if (normStatus == "delivered" || normStatus == "completed")
                {
                    query = query.Where(o => o.Status == OrderStatus.Completed);
                }
                else if (normStatus == "cancelled" || normStatus == "canceled")
                {
                    query = query.Where(o => o.Status == OrderStatus.CanceledByUser ||
                                             o.Status == OrderStatus.CanceledByStore ||
                                             o.Status == OrderStatus.ReturnByUser);
                }
            }

            int totalCount = await query.CountAsync();

            var orders = await query
                .OrderByDescending(o => o.OrderDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (orders, totalCount);
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }

        public async Task<Order> UpdateOrderAsync(Order order)
        {
            _context.Update(order);
           await  SaveChangesAsync();
            return order;
        }




        private string GenerateQRCodeBase64(string input)
        {
            using QRCodeGenerator qrGenerator = new();
            using QRCodeData qrCodeData = qrGenerator.CreateQrCode(input, QRCodeGenerator.ECCLevel.Q);
            using Base64QRCode qrCode = new(qrCodeData);
            return qrCode.GetGraphic(20); // Returns base64 PNG string
        }
    }
}
