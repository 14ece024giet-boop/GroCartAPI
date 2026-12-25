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

        public async Task<IEnumerable<DeliveryPointDto>> GetAllAsync()
        {
            return await _repo.GetAsync(
                filter: null,
                selector: x => new DeliveryPointDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Address = x.Address,
                    PinCode = x.PinCode,
                    City = x.City,
                    Latitude = x.Latitude,
                    Longitude = x.Longitude,
                    IsActive = x.IsActive
                }
            );
        }

        public async Task<DeliveryPointDto?> GetByIdAsync(int id)
        {
            var result = await _repo.GetAsync(
                filter: x => x.Id == id,
                selector: x => new DeliveryPointDto
                {
                    Id = x.Id,
                    Name = x.Name,
                    Address = x.Address,
                    PinCode = x.PinCode,
                    City = x.City,
                    Latitude = x.Latitude,
                    Longitude = x.Longitude,
                    IsActive = x.IsActive
                }
            );

            return result.FirstOrDefault();
        }

        public async Task AddAsync(CreateDeliveryPointDto dto)
        {
            var entity = new DeliveryPointAddress
            {
                Name = dto.Name,
                Address = dto.Address,
                PinCode = dto.PinCode?.Trim(),
                City = dto.City?.Trim(),
                Latitude = dto.Latitude,
                Longitude = dto.Longitude,
                IsActive = dto.IsActive
            };

            await _repo.AddAsync(entity);
        }

        public async Task<bool> UpdateAsync(int id, UpdateDeliveryPointDto dto)
        {
            var entity = await _repo.GetByIdAsync(id);
            if (entity == null) return false;

            entity.Name = dto.Name;
            entity.Address = dto.Address;
            entity.PinCode = dto.PinCode?.Trim();
            entity.City = dto.City?.Trim();
            entity.Latitude = dto.Latitude;
            entity.Longitude = dto.Longitude;
            entity.IsActive = dto.IsActive;

            _repo.Update(entity);
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await _repo.GetByIdAsync(id);
            if (entity == null) return false;

            _repo.Delete(entity);
            return true;
        }
    }
}
