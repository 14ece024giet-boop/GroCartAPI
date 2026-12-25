using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.Service
{
    public class CategoryService : ICategoryService
    {
        private readonly ICategoryRepository _categoryRepository;

        public CategoryService(ICategoryRepository categoryRepository)
        {
            _categoryRepository = categoryRepository;
        }

        public async Task<IEnumerable<Category>> GetAllCategoriesAsync()
        {
            return await _categoryRepository.GetAllCategoriesAsync();
        }

        public async Task<Category> GetCategoryByIdAsync(int categoryId)
        {
            return await _categoryRepository.GetCategoryByIdAsync(categoryId);
        }

        public async Task<CategoryCreateDto> CreateCategoryAsync(CategoryCreateDto category)
        {
            var newCategory = new Category()
            {
                Name = category.Name,
                SectionId = category.SectionId
            };
            await _categoryRepository.AddCategoryAsync(newCategory);
            await _categoryRepository.SaveChangesAsync();
            return category;
        }

        public async Task<Category> UpdateCategoryAsync(Category category)
        {
            var existing = await _categoryRepository.GetCategoryByIdAsync(category.Id);
            if (existing == null) return null;

            existing.Name = category.Name;
            //existing.Description = category.Description;

            _categoryRepository.UpdateCategory(existing);
            await _categoryRepository.SaveChangesAsync();

            return existing;
        }

        public async Task<bool> DeleteCategoryAsync(int categoryId)
        {
            var existing = await _categoryRepository.GetCategoryByIdAsync(categoryId);
            if (existing == null) return false;

            _categoryRepository.DeleteCategory(existing);
            await _categoryRepository.SaveChangesAsync();
            return true;
        }

    }
}
