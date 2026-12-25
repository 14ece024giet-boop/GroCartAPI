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

            string? sectionName = order.OrderItems
                ?.Select(oi => oi.Product?.Category?.Section?.Name)
                .FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));

            var dto = new DeliveryOrderDetailsDto
            {
                OrderId = order.Id,
                OrderDate = order.OrderDate,
                OrderStatus = order.Status.ToString(),
                Recipient = new RecipientDto
                {
                    Name = order.UserAddress?.User?.Name ?? "Customer",
                    ContactNumber = order.UserAddress?.User?.PhoneNumber ?? ""
                },
                DeliveryAddress = new DeliveryAddressDto
                {
                    AddressLine1 = order.UserAddress?.DeliveryPointAddress?.Name ?? "N/A",
                    RoomNumber = order.UserAddress?.RoomNumber ?? "",
                },
                Items = order.OrderItems.Select(item => new ItemDto
                {
                    ProductId = item.ProductId.ToString(),
                    Name = item.Product?.Name ?? "Item",
                    Quantity = item.Quantity
                }).ToList(),
                Payment = new PaymentDto
                {
                    DeliveryType = order.DeliveryType ?? "COD",
                    AmountToCollect = string.Equals(order.DeliveryType, "COD", StringComparison.OrdinalIgnoreCase) ? order.TotalAmount : 0
                },
                QrCodeData = order.OrderQRCode ?? $"GROCART-ORDER-{order.Id}",
                StoreName = order.Seller?.StoreName ?? "GroCart Store",
                StoreAddress = order.Seller?.Address ?? "Township Store",
                SectionName = sectionName ?? "Grocery",
                RiderId = order.RiderId,
                RiderName = order.RiderName,
                RiderPayout = order.RiderPayout,
                OtpVerified = order.OtpVerified
            };

            return dto;
        }

        private async Task EnsureTableExistsAsync()
        {
            if (_dbContext.Database.IsNpgsql()) return;
            try
            {
                var sql = @"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[DeliveryFeeConfigs]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[DeliveryFeeConfigs] (
        [Id] INT IDENTITY(1,1) NOT NULL PRIMARY KEY,
        [FreeDeliveryThreshold] DECIMAL(18,2) NOT NULL DEFAULT 499.00,
        [StandardDeliveryFee] DECIMAL(18,2) NOT NULL DEFAULT 20.00,
        [BaseDistanceKm] DECIMAL(10,2) NOT NULL DEFAULT 2.00,
        [PerKmFeeAfterBase] DECIMAL(18,2) NOT NULL DEFAULT 6.00,
        [MaxDeliveryRadiusKm] DECIMAL(10,2) NOT NULL DEFAULT 5.00,
        [RoadWindingFactor] DECIMAL(10,2) NOT NULL DEFAULT 1.25,
        [MinRiderPayout] DECIMAL(18,2) NOT NULL DEFAULT 25.00,
        [FreeOverBaseDistanceOnly] BIT NOT NULL DEFAULT 1,
        [ChargeRoundUpPerKm] BIT NOT NULL DEFAULT 1,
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
                    config = new DeliveryFeeConfig { IsActive = true, UpdatedAt = DateTime.UtcNow };
                    _dbContext.DeliveryFeeConfigs.Add(config);
                    await _dbContext.SaveChangesAsync();
                }

                return config;
            }
            catch
            {
                return new DeliveryFeeConfig { IsActive = true, UpdatedAt = DateTime.UtcNow };
            }
        }

        public async Task<DeliveryFeeConfig> UpdateDeliveryFeeConfigAsync(decimal threshold, decimal fee)
        {
            var existing = await GetDeliveryFeeConfigAsync();
            existing.FreeDeliveryThreshold = threshold;
            existing.StandardDeliveryFee = fee;
            existing.UpdatedAt = DateTime.UtcNow;
            await _dbContext.SaveChangesAsync();
            return existing;
        }

        public async Task<DeliveryFeeConfig> UpdateDeliveryFeeConfigAsync(DeliveryFeeConfig updatedConfig)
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
                    FreeDeliveryThreshold = updatedConfig.FreeDeliveryThreshold,
                    StandardDeliveryFee = updatedConfig.StandardDeliveryFee,
                    BaseDistanceKm = updatedConfig.BaseDistanceKm,
                    PerKmFeeAfterBase = updatedConfig.PerKmFeeAfterBase,
                    MaxDeliveryRadiusKm = updatedConfig.MaxDeliveryRadiusKm,
                    RoadWindingFactor = updatedConfig.RoadWindingFactor > 0 ? updatedConfig.RoadWindingFactor : 1.00m,
                    MinRiderPayout = updatedConfig.MinRiderPayout,
                    DefaultProductCommissionPercent = updatedConfig.DefaultProductCommissionPercent,
                    MaxRiderCodLimit = updatedConfig.MaxRiderCodLimit,
                    FreeOverBaseDistanceOnly = updatedConfig.FreeOverBaseDistanceOnly,
                    ChargeRoundUpPerKm = updatedConfig.ChargeRoundUpPerKm,
                    IsActive = true,
                    UpdatedAt = DateTime.UtcNow
                };
                _dbContext.DeliveryFeeConfigs.Add(config);
            }
            else
            {
                config.FreeDeliveryThreshold = updatedConfig.FreeDeliveryThreshold;
                config.StandardDeliveryFee = updatedConfig.StandardDeliveryFee;
                config.BaseDistanceKm = updatedConfig.BaseDistanceKm;
                config.PerKmFeeAfterBase = updatedConfig.PerKmFeeAfterBase;
                config.MaxDeliveryRadiusKm = updatedConfig.MaxDeliveryRadiusKm;
                config.RoadWindingFactor = updatedConfig.RoadWindingFactor > 0 ? updatedConfig.RoadWindingFactor : 1.00m;
                config.MinRiderPayout = updatedConfig.MinRiderPayout;
                config.DefaultProductCommissionPercent = updatedConfig.DefaultProductCommissionPercent;
                config.MaxRiderCodLimit = updatedConfig.MaxRiderCodLimit;
                config.FreeOverBaseDistanceOnly = updatedConfig.FreeOverBaseDistanceOnly;
                config.ChargeRoundUpPerKm = updatedConfig.ChargeRoundUpPerKm;
                config.UpdatedAt = DateTime.UtcNow;
            }

            await _dbContext.SaveChangesAsync();
            return config;
        }

        public async Task<decimal> CalculateDeliveryFeeAsync(decimal subtotal, string deliveryType)
        {
            if (deliveryType?.ToLower() == "pickup" || deliveryType?.ToLower() == "takeaway")
                return 0m;

            var config = await GetDeliveryFeeConfigAsync();
            return subtotal >= config.FreeDeliveryThreshold ? 0m : config.StandardDeliveryFee;
        }

        public DeliveryEvaluationResult EvaluateDeliveryForStore(
            Seller? seller,
            DeliveryPointAddress? deliveryPoint,
            double? customerLat,
            double? customerLng,
            string? customerPinCode,
            decimal storeNetSubtotal,
            string? deliveryType,
            DeliveryFeeConfig config)
        {
            bool isSelfPickup = string.Equals(deliveryType, "pickup", StringComparison.OrdinalIgnoreCase)
                || string.Equals(deliveryType, "takeaway", StringComparison.OrdinalIgnoreCase);

            decimal maxRadius = (seller?.DeliveryRadiusKm is > 0)
                ? seller.DeliveryRadiusKm.Value
                : config.MaxDeliveryRadiusKm;

            string? resolvedPin = !string.IsNullOrWhiteSpace(customerPinCode)
                ? customerPinCode.Trim()
                : deliveryPoint?.PinCode;

            var eval = new DeliveryEvaluationResult
            {
                IsDeliverable = true,
                BaseDistanceKm = config.BaseDistanceKm,
                MaxDeliveryRadiusKm = maxRadius,
                PerKmFeeAfterBase = config.PerKmFeeAfterBase,
                LocalityName = deliveryPoint?.Name,
                PinCode = resolvedPin
            };

            if (isSelfPickup)
            {
                eval.DeliveryFee = 0m;
                eval.RiderPayout = 0m;
                return eval;
            }

            // 1. Locality / PIN Code Serviceability Check
            if (deliveryPoint != null && !deliveryPoint.IsActive)
            {
                eval.IsDeliverable = false;
                eval.RestrictionReason = $"Locality '{deliveryPoint.Name}'{(string.IsNullOrEmpty(deliveryPoint.PinCode) ? "" : $" ({deliveryPoint.PinCode})")} is currently out of service area.";
                return eval;
            }

            // 2. Store Allowed Locality Zones Whitelist Check (if configured on Seller)
            if (seller != null && deliveryPoint != null && (seller.RestrictToAllowedZones || seller.AllowedZones.Count > 0))
            {
                bool matchesZone = seller.AllowedZones.Any(z => z.DeliveryPointId == deliveryPoint.Id);
                if (!matchesZone)
                {
                    eval.IsDeliverable = false;
                    eval.RestrictionReason = $"{seller.StoreName} does not serve '{deliveryPoint.Name}'{(string.IsNullOrEmpty(resolvedPin) ? "" : $" (PIN {resolvedPin})")} — Out of Service Locality.";
                    return eval;
                }
            }

            // 3. Distance Calculation (Customer GPS -> Fallback to Locality Coords vs Seller Store Coords)
            double? targetLat = customerLat ?? deliveryPoint?.Latitude;
            double? targetLng = customerLng ?? deliveryPoint?.Longitude;
            double? storeLat = seller?.Latitude;
            double? storeLng = seller?.Longitude;

            decimal distanceKm = 0m;
            if (targetLat.HasValue && targetLng.HasValue && storeLat.HasValue && storeLng.HasValue)
            {
                double straightKm = CalculateHaversineKm(storeLat.Value, storeLng.Value, targetLat.Value, targetLng.Value);
                decimal winding = config.RoadWindingFactor > 0 ? config.RoadWindingFactor : 1.0m;
                distanceKm = Math.Round((decimal)straightKm * winding, 2);
            }
            eval.DistanceKm = distanceKm;

            // 4. Radius Cap Check
            if (maxRadius > 0 && distanceKm > maxRadius)
            {
                eval.IsDeliverable = false;
                eval.RestrictionReason = $"{seller?.StoreName ?? "Store"} delivers up to {maxRadius:0.##} km; selected location is {distanceKm:0.##} km away (Out of Delivery Range).";
                return eval;
            }

            // 5. Configurable Distance Tier Fee: Default Fee up to BaseDistanceKm, then PerKmFeeAfterBase
            decimal extraKmRaw = Math.Max(0m, distanceKm - config.BaseDistanceKm);
            decimal billableExtraKm = config.ChargeRoundUpPerKm ? Math.Ceiling(extraKmRaw) : Math.Round(extraKmRaw, 2);
            decimal extraFee = Math.Round(billableExtraKm * config.PerKmFeeAfterBase, 2);

            bool meetsFreeThreshold = storeNetSubtotal >= config.FreeDeliveryThreshold;
            decimal baseFee = meetsFreeThreshold ? 0m : config.StandardDeliveryFee;

            eval.BaseDeliveryFee = baseFee;
            if (meetsFreeThreshold)
            {
                eval.ExtraDistanceFee = config.FreeOverBaseDistanceOnly ? extraFee : 0m;
                eval.DeliveryFee = eval.ExtraDistanceFee;
            }
            else
            {
                eval.ExtraDistanceFee = extraFee;
                eval.DeliveryFee = baseFee + extraFee;
            }

            eval.RiderPayout = Math.Max(config.MinRiderPayout, eval.DeliveryFee);
            return eval;
        }

        private static double CalculateHaversineKm(double lat1, double lon1, double lat2, double lon2)
        {
            const double earthRadiusKm = 6371.0;
            double dLat = DegreesToRadians(lat2 - lat1);
            double dLon = DegreesToRadians(lon2 - lon1);
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(DegreesToRadians(lat1)) * Math.Cos(DegreesToRadians(lat2))
                * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
            return earthRadiusKm * c;
        }

        private static double DegreesToRadians(double deg) => deg * (Math.PI / 180.0);
    }
}
