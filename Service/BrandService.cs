using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class BrandService : IBrandService
    {
        private readonly IBrandRepository _brandRepository;

        public BrandService(IBrandRepository brandRepository)
        {
            _brandRepository = brandRepository;
        }

        public async Task<IEnumerable<Brand>> GetAllBrandsAsync()
        {
            return await _brandRepository.GetAllBrandsAsync();
        }

        public async Task<Brand> GetBrandByIdAsync(int brandId)
        {
            return await _brandRepository.GetBrandByIdAsync(brandId);
        }

        public async Task<BrandCreateDto> CreateBrandAsync(BrandCreateDto brand)
        {
            var newBrand = new Brand()
            {
                Name = brand.Name,
            };
            await _brandRepository.AddBrandAsync(newBrand);
            await _brandRepository.SaveChangesAsync();
            return brand;
        }

        public async Task<Brand> UpdateBrandAsync(Brand brand)
        {
            var existing = await _brandRepository.GetBrandByIdAsync(brand.Id);
            if (existing == null) return null;

            existing.Name = brand.Name;
            //existing.Description = brand.Description;

            _brandRepository.UpdateBrand(existing);
            await _brandRepository.SaveChangesAsync();

            return existing;
        }

        public async Task<bool> DeleteBrandAsync(int brandId)
        {
            var existing = await _brandRepository.GetBrandByIdAsync(brandId);
            if (existing == null) return false;

            _brandRepository.DeleteBrand(existing);
            await _brandRepository.SaveChangesAsync();
            return true;
        }
    }
}
