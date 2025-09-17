using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface IUserAddressService
    {
        Task<int> CreateAddressAsync(CreateUserAddressDto dto, string userId);
        Task<UserAddressDto> GetAddressByIdAsync(string userId);
        Task<IEnumerable<UserAddressDto>> GetUserAddressesAsync(string userId);
        Task UpdateAddressAsync(CreateUserAddressDto dto, string userId);
        Task DeleteAddressAsync(int id, string userId);
    }

}
