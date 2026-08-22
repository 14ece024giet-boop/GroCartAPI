using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Delivery;

namespace GroCartAPI.IService
{
    public interface IDeliveryPointAddressService
    {
        Task<IEnumerable<DeliveryPointDto>> GetAllAsync();

        Task<DeliveryPointDto?> GetByIdAsync(int id);

        Task AddAsync(CreateDeliveryPointDto dto);

        Task<bool> UpdateAsync(int id, UpdateDeliveryPointDto dto);

        Task<bool> DeleteAsync(int id);
    }
}
