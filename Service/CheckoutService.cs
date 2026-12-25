using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public class CheckoutService : ICheckoutService
    {
        private readonly IProductRepository _productRepo;
        private readonly IDeliveryService _deliveryService;
        private readonly IFlashSalePricingService _flashSalePricing;
        private readonly ApplicationDbContext _db;

        public CheckoutService(
            IProductRepository productRepo,
            IDeliveryService deliveryService,
            IFlashSalePricingService flashSalePricing,
            ApplicationDbContext db)
        {
            _productRepo = productRepo;
            _deliveryService = deliveryService;
            _flashSalePricing = flashSalePricing;
            _db = db;
        }

        public async Task<CheckoutSummaryDto> CalculateSummaryAsync(CheckoutSummaryRequestDto request, string? userId = null)
        {
            var productIds = request.CartItems.Select(ci => ci.ProductId).Distinct().ToList();
            var products = await _db.Products
                .AsNoTracking()
                .Include(p => p.Seller)
                    .ThenInclude(s => s!.AllowedZones)
                .Include(p => p.Category)
                    .ThenInclude(c => c!.Section)
                .Where(p => productIds.Contains(p.Id))
                .ToListAsync();

            var productMap = products.ToDictionary(p => p.Id);
            var (_, dealMap) = await _flashSalePricing.GetActiveDealMapAsync(productIds);
            var feeConfig = await _deliveryService.GetDeliveryFeeConfigAsync();

            // Resolve Customer Locality & Coordinates (Request overrides -> Saved UserAddress -> Locality fallback)
            UserAddress? savedAddr = null;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                savedAddr = await _db.UserAddresses
                    .AsNoTracking()
                    .Include(ua => ua.DeliveryPointAddress)
                    .FirstOrDefaultAsync(ua => ua.UserId == userId);
            }

            DeliveryPointAddress? targetPoint = null;
            if (request.DeliveryPointId is > 0)
            {
                targetPoint = await _db.DeliveryPointAddresses
                    .AsNoTracking()
                    .FirstOrDefaultAsync(dp => dp.Id == request.DeliveryPointId.Value);
            }
            targetPoint ??= savedAddr?.DeliveryPointAddress;

            double? customerLat = request.Latitude ?? savedAddr?.Latitude;
            double? customerLng = request.Longitude ?? savedAddr?.Longitude;
            string? customerPin = !string.IsNullOrWhiteSpace(request.PinCode) ? request.PinCode : savedAddr?.PinCode;

            // Group cart items by SellerId (1 Order per Store)
            var storeGroups = request.CartItems
                .Where(ci => productMap.ContainsKey(ci.ProductId))
                .GroupBy(ci => productMap[ci.ProductId].SellerId)
                .ToList();

            decimal totalSubtotal = 0m;
            var rawGroups = new List<(Guid SellerId, Seller? Seller, string StoreName, string SectionName, int ItemCount, decimal Subtotal)>();

            foreach (var grp in storeGroups)
            {
                decimal grpSub = 0m;
                int grpQty = 0;
                Seller? seller = null;
                string storeName = "GroCart Central Store";
                string sectionName = "Grocery";

                foreach (var ci in grp)
                {
                    var p = productMap[ci.ProductId];
                    seller ??= p.Seller;
                    decimal normalPx = p.DiscountPrice > 0 ? p.DiscountPrice : p.Price;
                    bool hasLiveDeal = dealMap.TryGetValue(p.Id, out var deal) &&
                        (deal.AllocatedQuantity <= 0 || deal.SoldQuantity < deal.AllocatedQuantity);
                    decimal priceToUse = (hasLiveDeal && deal!.DealPrice is > 0) ? deal.DealPrice.Value : normalPx;
                    grpSub += priceToUse * ci.Quantity;
                    grpQty += ci.Quantity;
                    if (p.Seller != null && !string.IsNullOrWhiteSpace(p.Seller.StoreName))
                        storeName = p.Seller.StoreName;
                    if (p.Category?.Section != null)
                        sectionName = p.Category.Section.Name;
                }

                totalSubtotal += grpSub;
                rawGroups.Add((grp.Key, seller, storeName, sectionName, grpQty, grpSub));
            }

            decimal totalDiscount = await _productRepo.GetDiscountAmountAsync(request.CouponCode, totalSubtotal);
            decimal totalDeliveryFee = 0m;
            decimal remainingDiscount = totalDiscount;
            bool allDeliverable = true;
            string? firstRestriction = null;
            var breakdowns = new List<StoreCheckoutBreakdownDto>();

            for (int i = 0; i < rawGroups.Count; i++)
            {
                var g = rawGroups[i];
                decimal storeDiscount = (i == rawGroups.Count - 1)
                    ? remainingDiscount
                    : (totalSubtotal > 0 ? Math.Round(totalDiscount * (g.Subtotal / totalSubtotal), 2) : 0m);
                remainingDiscount = Math.Max(0m, remainingDiscount - storeDiscount);

                decimal storeNet = Math.Max(0m, g.Subtotal - storeDiscount);

                var eval = _deliveryService.EvaluateDeliveryForStore(
                    g.Seller,
                    targetPoint,
                    customerLat,
                    customerLng,
                    customerPin,
                    storeNet,
                    request.DeliveryType,
                    feeConfig);

                if (!eval.IsDeliverable)
                {
                    allDeliverable = false;
                    firstRestriction ??= eval.RestrictionReason;
                }

                decimal freeRemaining = (request.DeliveryType?.ToLower() is "pickup" or "takeaway")
                    ? 0m
                    : Math.Max(0m, feeConfig.FreeDeliveryThreshold - storeNet);

                totalDeliveryFee += eval.DeliveryFee;

                breakdowns.Add(new StoreCheckoutBreakdownDto
                {
                    SellerId = g.SellerId,
                    StoreName = g.StoreName,
                    SectionName = g.SectionName,
                    ItemCount = g.ItemCount,
                    Subtotal = g.Subtotal,
                    Discount = storeDiscount,
                    DeliveryFee = eval.DeliveryFee,
                    BaseDeliveryFee = eval.BaseDeliveryFee,
                    ExtraDistanceFee = eval.ExtraDistanceFee,
                    BaseDistanceKm = eval.BaseDistanceKm,
                    DistanceKm = eval.DistanceKm,
                    MaxDeliveryRadiusKm = eval.MaxDeliveryRadiusKm,
                    PerKmFeeAfterBase = eval.PerKmFeeAfterBase,
                    IsDeliverable = eval.IsDeliverable,
                    RestrictionReason = eval.RestrictionReason,
                    LocalityName = eval.LocalityName,
                    PinCode = eval.PinCode,
                    FreeDeliveryThreshold = feeConfig.FreeDeliveryThreshold,
                    FreeDeliveryRemaining = freeRemaining,
                    StoreTotal = storeNet + eval.DeliveryFee
                });
            }

            return new CheckoutSummaryDto
            {
                Subtotal = totalSubtotal,
                Discount = totalDiscount,
                DeliveryFee = totalDeliveryFee,
                GrandTotal = Math.Max(0m, totalSubtotal - totalDiscount) + totalDeliveryFee,
                StoreOrderCount = breakdowns.Count > 0 ? breakdowns.Count : 1,
                AllStoresDeliverable = allDeliverable,
                DeliveryRestrictionMessage = firstRestriction,
                CustomerLocalityName = targetPoint?.Name,
                CustomerPinCode = !string.IsNullOrWhiteSpace(customerPin) ? customerPin : targetPoint?.PinCode,
                StoreBreakdowns = breakdowns
            };
        }
    }
}
