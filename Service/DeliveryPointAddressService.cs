using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class DeliveryPointAddressService : IDeliveryPointAddressService
    {
        private readonly IDeliveryPointAddressRepository _repository;

        public DeliveryPointAddressService(IDeliveryPointAddressRepository repository)
        {
            _repository = repository;
        }

        public async Task<IEnumerable<DeliveryPointAddress>> GetAllDeliveryPointsAsync()
        {
            return await _repository.GetAllAsync();
        }

        public async Task<DeliveryPointAddress?> GetDeliveryPointByIdAsync(int id)
        {
            return await _repository.GetByIdAsync(id);
        }

        public async Task AddDeliveryPointAsync(DeliveryPointAddress address)
        {
            await _repository.AddAsync(address);
        }
    }
}
