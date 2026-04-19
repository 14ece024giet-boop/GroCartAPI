using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Repository
{
    public class DeliveryPointAddressRepository : IDeliveryPointAddressRepository
    {
        private readonly ApplicationDbContext _context;

        public DeliveryPointAddressRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<DeliveryPointAddress>> GetAllAsync()
        {
            return await _context.DeliveryPointAddresses.ToListAsync();
        }

        public async Task<DeliveryPointAddress?> GetByIdAsync(int id)
        {
            return await _context.DeliveryPointAddresses.FindAsync(id);
        }

        public async Task AddAsync(DeliveryPointAddress address)
        {
            _context.DeliveryPointAddresses.Add(address);
            await _context.SaveChangesAsync();
        }

    }
}
