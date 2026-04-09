using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Repository
{
    public class UserAddressRepository : IUserAddressRepository
    {
        private readonly ApplicationDbContext _context;

        public UserAddressRepository(ApplicationDbContext context)
        {
            _context = context;
        }

      
           public async Task<UserAddress?> GetByIdAsync(string id)
        {
            return await _context.UserAddresses
                .Include(ua => ua.DeliveryPointAddress)
                .Include(ua => ua.User)
                .FirstOrDefaultAsync(ua => ua.UserId == id);
        }
        


        public async Task<IEnumerable<UserAddress>> GetByUserAsync(string userId)
        {
            return await _context.UserAddresses
                .Include(ua => ua.DeliveryPointAddress)
                .Where(ua => ua.UserId == userId)
                .ToListAsync();
        }

        public async Task AddAsync(UserAddress address)
        {
            _context.UserAddresses.Add(address);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(UserAddress address)
        {
            _context.UserAddresses.Update(address);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var address = await _context.UserAddresses.FindAsync(id);
            if (address != null)
            {
                _context.UserAddresses.Remove(address);
                await _context.SaveChangesAsync();
            }
        }

    }
}
