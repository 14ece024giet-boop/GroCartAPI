using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Repository
{
    public class SellerRepository : ISellerRepository
    {
        private readonly ApplicationDbContext _context;

        public SellerRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Seller?> GetByUserIdAsync(string userId)
        {
            return await _context.Sellers
                .Include(s => s.Products)
                .FirstOrDefaultAsync(s => s.UserId == userId);
        }

        public async Task<bool> SellerExistsAsync(string userId)
        {
            return await _context.Sellers.AnyAsync(s => s.UserId == userId);
        }

        public async Task AddAsync(Seller seller)
        {
            await _context.Sellers.AddAsync(seller);
        }

        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }
    }
}