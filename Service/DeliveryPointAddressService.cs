using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Delivery;

namespace GroCartAPI.Service
{
    public class DeliveryPointAddressService : IDeliveryPointAddressService
    {
        private readonly IGenericRepository<DeliveryPointAddress> _repo;

        public DeliveryPointAddressService(IGenericRepository<DeliveryPointAddress> repo)
        {
            _repo = repo;
        }

        // 🔹 GET ALL
        public async Task<IEnumerable<DeliveryPointDto>> GetAllAsync()
        {
            return await _repo.GetAsync(
                filter: null,
                selector: x => new DeliveryPointDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Address = x.Address
                }
            );
        }

        // 🔹 GET BY ID
        public async Task<DeliveryPointDto?> GetByIdAsync(int id)
        {
            var result = await _repo.GetAsync(
                filter: x => x.Id == id,
                selector: x => new DeliveryPointDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Address = x.Address
                }
            );

            return result.FirstOrDefault();
        }

        // 🔹 CREATE
        public async Task AddAsync(CreateDeliveryPointDto dto)
        {
            var entity = new DeliveryPointAddress
            {
                Name = dto.Name,
                Address = dto.Address
            };

            await _repo.AddAsync(entity);
        }

        // 🔹 UPDATE
        public async Task<bool> UpdateAsync(int id, UpdateDeliveryPointDto dto)
        {
            var entity = await _repo.GetByIdAsync(id);
            if (entity == null) return false;

            entity.Name = dto.Name;
            entity.Address = dto.Address;

            _repo.Update(entity);

            return true;
        }

        // 🔹 DELETE
        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await _repo.GetByIdAsync(id);
            if (entity == null) return false;

            _repo.Delete(entity);

            return true;
        }
    }
}