using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IRepository
{
    public interface IDeliveryPointAddressRepository
    {
        Task<IEnumerable<DeliveryPointAddress>> GetAllAsync();
        Task<DeliveryPointAddress?> GetByIdAsync(int id);
        Task AddAsync(DeliveryPointAddress address);
    }
}
