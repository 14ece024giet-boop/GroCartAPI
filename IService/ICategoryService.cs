using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IService
{
    public interface ICategoryService
    {
        Task<IEnumerable<Category>> GetAllCategoriesAsync();
        Task<Category> GetCategoryByIdAsync(int categoryId);
        Task<CategoryCreateDto> CreateCategoryAsync(CategoryCreateDto category);
        Task<Category> UpdateCategoryAsync(Category category);
        Task<bool> DeleteCategoryAsync(int categoryId);
    }
}
