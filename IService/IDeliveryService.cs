using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface IDeliveryService
    {
        Task<DeliveryOrderDetailsDto> GetDeliveryOrderDetailsAsync(int orderId);
        Task<DeliveryFeeConfig> GetDeliveryFeeConfigAsync();
        Task<DeliveryFeeConfig> UpdateDeliveryFeeConfigAsync(decimal threshold, decimal fee);
        Task<decimal> CalculateDeliveryFeeAsync(decimal subtotal, string deliveryType);
    }
}
