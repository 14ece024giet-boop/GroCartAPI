using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Repository
{
    public class BrandRepository : IBrandRepository
    {
        private readonly ApplicationDbContext _dbContext;

        public BrandRepository(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<IEnumerable<Brand>> GetAllBrandsAsync()
        {
            return await _dbContext.Brands.ToListAsync();
        }

        public async Task<Brand> GetBrandByIdAsync(int brandId)
        {
            return await _dbContext.Brands.FindAsync(brandId);
        }

        public async Task AddBrandAsync(Brand brand)
        {
            await _dbContext.Brands.AddAsync(brand);
        }

        public void UpdateBrand(Brand brand)
        {
            _dbContext.Brands.Update(brand);
        }

        public void DeleteBrand(Brand brand)
        {
            _dbContext.Brands.Remove(brand);
        }

        public async Task SaveChangesAsync()
        {
            await _dbContext.SaveChangesAsync();
        }

    }
}
