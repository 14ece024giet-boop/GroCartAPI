using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface IDeliveryPointAddressService
    {
        Task<IEnumerable<DeliveryPointAddress>> GetAllDeliveryPointsAsync();
        Task<DeliveryPointAddress?> GetDeliveryPointByIdAsync(int id);
        Task AddDeliveryPointAsync(DeliveryPointAddress address);
    }
}
