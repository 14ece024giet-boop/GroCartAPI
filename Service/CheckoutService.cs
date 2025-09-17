using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class CheckoutService: ICheckoutService
    {
        private readonly IProductRepository _productRepo;

        public CheckoutService(IProductRepository productRepo)
        {
            _productRepo = productRepo;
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
                // else: product not found; you may want to handle error or ignore
            }

            // 3. Compute discount based on coupon
            decimal discount = await _productRepo.GetDiscountAmountAsync(request.CouponCode, subtotal);

            // 4. Compute delivery fee
            decimal deliveryFee = await _productRepo.GetDeliveryFeeAsync(request.DeliveryType);

            // 5. Compute grand total
            decimal grandTotal = subtotal - discount + deliveryFee;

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
