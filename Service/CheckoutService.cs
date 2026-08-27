using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class CheckoutService: ICheckoutService
    {
        private readonly IProductRepository _productRepo;
        private readonly IDeliveryService _deliveryService;

        public CheckoutService(IProductRepository productRepo, IDeliveryService deliveryService)
        {
            _productRepo = productRepo;
            _deliveryService = deliveryService;
        }
        public async Task<CheckoutSummaryDto> CalculateSummaryAsync(CheckoutSummaryRequestDto request)
        {
            // 1. Get product info from DB
            var productIds = request.CartItems.Select(ci => ci.ProductId).ToList();
            var products = await _productRepo.GetProductsByIdsAsync(productIds);

            // 2. Compute subtotal using latest prices
            decimal subtotal = 0m;
            foreach (var ci in request.CartItems)
            {
                var prod = products.FirstOrDefault(p => p.Id == ci.ProductId);
                if (prod != null)
                {
                    decimal priceToUse = prod.DiscountPrice > 0 ? prod.DiscountPrice : prod.Price;
                    subtotal += priceToUse * ci.Quantity;
                }
            }

            // 3. Compute discount based on coupon
            decimal discount = await _productRepo.GetDiscountAmountAsync(request.CouponCode, subtotal);
            decimal discountedSubtotal = subtotal - discount;

            // 4. Compute delivery fee dynamically (Free if >= threshold, else standard fee)
            decimal deliveryFee = await _deliveryService.CalculateDeliveryFeeAsync(discountedSubtotal, request.DeliveryType);

            // 5. Compute grand total
            decimal grandTotal = discountedSubtotal + deliveryFee;

            return new CheckoutSummaryDto
            {
                Subtotal = subtotal,
                Discount = discount,
                DeliveryFee = deliveryFee,
                GrandTotal = grandTotal
            };
        }

    }
}
