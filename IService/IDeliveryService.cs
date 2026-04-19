using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface IDeliveryService
    {
        Task<DeliveryOrderDetailsDto> GetDeliveryOrderDetailsAsync(int orderId);
    }
}
