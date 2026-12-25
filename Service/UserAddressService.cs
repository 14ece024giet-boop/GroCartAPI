using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class UserAddressService : IUserAddressService
    {
        private readonly IUserAddressRepository _userAddressService;
        private readonly IDeliveryPointAddressService _deliveryPointAddressService;  // repo to fetch delivery points

        public UserAddressService(
            IUserAddressRepository repo,
            IDeliveryPointAddressService deliveryPointAddressService)
        {
            _userAddressService = repo;
            _deliveryPointAddressService = deliveryPointAddressService;
        }

        public async Task<int> CreateAddressAsync(CreateUserAddressDto dto, string userId)
        {
            // Validate delivery point exists
            var dp = await _deliveryPointAddressService.GetByIdAsync(dto.DeliveryPointId);
            if (dp == null)
            {
                throw new Exception("Invalid delivery point.");
            }

            var address = new UserAddress
            {
                UserId = userId,
                DeliveryPointId = dto.DeliveryPointId,
                RoomNumber = dto.RoomNumber ?? "",
                PinCode = !string.IsNullOrWhiteSpace(dto.PinCode) ? dto.PinCode.Trim() : dp.PinCode,
                Latitude = dto.Latitude ?? dp.Latitude,
                Longitude = dto.Longitude ?? dp.Longitude,
            };

            await _userAddressService.AddAsync(address);
            return address.Id;
        }

        public async Task<UserAddressDto> GetAddressByIdAsync(string userId)
        {
            var addr = await _userAddressService.GetByIdAsync(userId);
            if (addr == null || addr.UserId != userId)
            {
                return null; 
            }

            return new UserAddressDto
            {
                UserName = (addr.User?.Name ?? "") + (!string.IsNullOrEmpty(addr.User?.NormalizedUserName) ? " " + addr.User.NormalizedUserName : ""),
                DeliveryPointId = addr.DeliveryPointId,
                PhoneNumber = addr.User?.PhoneNumber ?? "",
                RoomNumber = addr.RoomNumber,
                DeliveryPointAddress = addr.DeliveryPointAddress?.Name ?? "",
                PinCode = !string.IsNullOrWhiteSpace(addr.PinCode) ? addr.PinCode : addr.DeliveryPointAddress?.PinCode,
                City = addr.DeliveryPointAddress?.City,
                Latitude = addr.Latitude ?? addr.DeliveryPointAddress?.Latitude,
                Longitude = addr.Longitude ?? addr.DeliveryPointAddress?.Longitude,
            };
        }

       

        public async Task UpdateAddressAsync(CreateUserAddressDto dto, string userId)
        {
            var addr = await _userAddressService.GetByIdAsync(userId);
            if (addr == null || addr.UserId != userId)
            {
                throw new Exception("Address not found or no permission.");
            }

            var dp = await _deliveryPointAddressService.GetByIdAsync(dto.DeliveryPointId);
            if (dp == null)
            {
                throw new Exception("Invalid delivery point.");
            }

            addr.DeliveryPointId = dto.DeliveryPointId;
            addr.RoomNumber = dto.RoomNumber ?? addr.RoomNumber;
            addr.PinCode = !string.IsNullOrWhiteSpace(dto.PinCode) ? dto.PinCode.Trim() : dp.PinCode;
            addr.Latitude = dto.Latitude ?? dp.Latitude;
            addr.Longitude = dto.Longitude ?? dp.Longitude;

            await _userAddressService.UpdateAsync(addr);
        }

        public async Task DeleteAddressAsync(int id,string userId)
        {
            var addr = await _userAddressService.GetByIdAsync(id.ToString());
            if (addr == null || addr.UserId != userId)
            {
                throw new Exception("Address not found or no permission.");
            }

            await _userAddressService.DeleteAsync(id);
        }

       
    }

}
