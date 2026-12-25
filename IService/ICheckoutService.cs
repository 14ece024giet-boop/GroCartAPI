using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface ICheckoutService
    {
        Task<CheckoutSummaryDto> CalculateSummaryAsync(CheckoutSummaryRequestDto request, string? userId = null);
    }
}
