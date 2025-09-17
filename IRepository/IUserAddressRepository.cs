using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IRepository
{
    public interface IUserAddressRepository
    {
        Task<UserAddress> GetByIdAsync(string id);
        Task<IEnumerable<UserAddress>> GetByUserAsync(string userId);
        Task AddAsync(UserAddress address);
        Task UpdateAsync(UserAddress address);
        Task DeleteAsync(int id);
    }
}

