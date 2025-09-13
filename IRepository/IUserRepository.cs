using GroCartAPI.Database;

namespace GroCartAPI.IRepository
{
    public interface IUserRepository
    {
        Task<ApplicationUser?> GetByPhoneNumberAsync(string phoneNumber);
        Task<ApplicationUser?> GetByEmailAsync(string email);
        Task CreateAsync(ApplicationUser user);
        Task UpdateAsync(ApplicationUser user);
        Task SaveChangesAsync();
    }
}
