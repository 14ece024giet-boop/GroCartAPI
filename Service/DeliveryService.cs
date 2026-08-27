using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public class DeliveryService : IDeliveryService
    {
        private readonly IOrderRepository _orderRepository;
        private readonly ApplicationDbContext _dbContext;

        public DeliveryService(IOrderRepository orderRepository, ApplicationDbContext dbContext)
        {
            _orderRepository = orderRepository;
            _dbContext = dbContext;
        }

        public async Task<DeliveryOrderDetailsDto> GetDeliveryOrderDetailsAsync(int orderId)
        {
            var order = await _orderRepository.GetOrderDetailsWithDeliveryAsync(orderId);

            if (order == null)
                return null;

            var dto = new DeliveryOrderDetailsDto
            {
                OrderId = order.Id,
                OrderDate = order.OrderDate,
                OrderStatus = order.Status.ToString(),
                Recipient = new RecipientDto
                {
                    Name = order.UserAddress.User.Name,
                    ContactNumber = order.UserAddress.User.PhoneNumber 
                },
                DeliveryAddress = new DeliveryAddressDto
                {
                    AddressLine1 = order?.UserAddress?.DeliveryPointAddress.Name ?? "N/A",
                    RoomNumber = order.UserAddress?.RoomNumber,
                   
                },
                Items = order.OrderItems.Select(item => new ItemDto
                {
                    ProductId = item.ProductId.ToString(),
                    Name = item.Product.Name,
                    Quantity = item.Quantity
                }).ToList(),
                Payment = new PaymentDto
                {
                    DeliveryType = order.DeliveryType,
                    AmountToCollect = order.DeliveryType == "COD" ? order.TotalAmount : 0
                },
                QrCodeData = $"https://yourdomain.com/qr/{order.Id}"
            };

            return dto;
        }

        private async Task EnsureTableExistsAsync()
        {
            try
            {
                var sql = @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[DeliveryFeeConfigs]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[DeliveryFeeConfigs] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [FreeDeliveryThreshold] DECIMAL(18,2) NOT NULL DEFAULT 499.00,
        [StandardDeliveryFee] DECIMAL(18,2) NOT NULL DEFAULT 20.00,
        [IsActive] BIT NOT NULL DEFAULT 1,
        [UpdatedAt] DATETIME2 NOT NULL DEFAULT GETUTCDATE()
    );
END";
                await _dbContext.Database.ExecuteSqlRawAsync(sql);
            }
            catch
            {
                // Ignore if already created or permission denied
            }
        }

        public async Task<DeliveryFeeConfig> GetDeliveryFeeConfigAsync()
        {
            await EnsureTableExistsAsync();

            try
            {
                var config = await _dbContext.DeliveryFeeConfigs
                    .Where(c => c.IsActive)
                    .OrderByDescending(c => c.UpdatedAt)
                    .FirstOrDefaultAsync();

                if (config == null)
                {
                    config = new DeliveryFeeConfig
                    {
                        FreeDeliveryThreshold = 499.00m,
                        StandardDeliveryFee = 20.00m,
                        IsActive = true,
                        UpdatedAt = DateTime.UtcNow
                    };
                    _dbContext.DeliveryFeeConfigs.Add(config);
                    await _dbContext.SaveChangesAsync();
                }

                return config;
            }
            catch
            {
                return new DeliveryFeeConfig
                {
                    FreeDeliveryThreshold = 499.00m,
                    StandardDeliveryFee = 20.00m,
                    IsActive = true,
                    UpdatedAt = DateTime.UtcNow
                };
            }
        }

        public async Task<DeliveryFeeConfig> UpdateDeliveryFeeConfigAsync(decimal threshold, decimal fee)
        {
            await EnsureTableExistsAsync();

            var config = await _dbContext.DeliveryFeeConfigs
                .Where(c => c.IsActive)
                .OrderByDescending(c => c.UpdatedAt)
                .FirstOrDefaultAsync();

            if (config == null)
            {
                config = new DeliveryFeeConfig
                {
                    FreeDeliveryThreshold = threshold,
                    StandardDeliveryFee = fee,
                    IsActive = true,
                    UpdatedAt = DateTime.UtcNow
                };
                _dbContext.DeliveryFeeConfigs.Add(config);
            }
            else
            {
                config.FreeDeliveryThreshold = threshold;
                config.StandardDeliveryFee = fee;
                config.UpdatedAt = DateTime.UtcNow;
            }

            await _dbContext.SaveChangesAsync();
            return config;
        }

        public async Task<decimal> CalculateDeliveryFeeAsync(decimal subtotal, string deliveryType)
        {
            if (deliveryType?.ToLower() == "pickup" || deliveryType?.ToLower() == "takeaway")
            {
                return 0m;
            }

            var config = await GetDeliveryFeeConfigAsync();
            return subtotal >= config.FreeDeliveryThreshold ? 0m : config.StandardDeliveryFee;
        }
    }
}
