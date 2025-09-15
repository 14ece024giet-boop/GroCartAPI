namespace GroCartAPI.Models.ProCatBranOrdAddPay
{
    public class HomeScreenResponseDto
    {
        public IEnumerable<ProductListItemDto> BestSellingItems { get; set; }
        public IEnumerable<ProductListItemDto> ExclusiveItems { get; set; }
        //public IEnumerable<ProductListItemDto> FlashSaleItems { get; set; }
        //public IEnumerable<ProductListItemDto> DiscountedItems { get; set; }

        //// Future Extensions
        //public IEnumerable<ProductListItemDto> TopRatedItems { get; set; }
        //public IEnumerable<ProductListItemDto> FrequentlyBoughtItems { get; set; }
        //public IEnumerable<ProductListItemDto> SubscriptionEligibleItems { get; set; }
    }
}
