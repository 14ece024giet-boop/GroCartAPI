using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
   
    public class CategoryController : ControllerBase
    {
        private readonly ICategoryService _categoryService;

        public CategoryController(ICategoryService categoryService)
        {
            _categoryService = categoryService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllCategories()
        {
            try
            {
                var categories = await _categoryService.GetAllCategoriesAsync();
                return Ok(new ApiResponse<IEnumerable<Category>>(true, "Categories retrieved successfully.", categories));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to get categories: {ex.Message}"));
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetCategoryById(int id)
        {
            try
            {
                var category = await _categoryService.GetCategoryByIdAsync(id);
                if (category == null)
                    return NotFound(new ApiResponse<object>(false, "Category not found."));

                return Ok(new ApiResponse<Category>(true, "Category retrieved successfully.", category));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to get category: {ex.Message}"));
            }
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateCategory([FromBody] CategoryCreateDto category)
        {
            try
            {
                var created = await _categoryService.CreateCategoryAsync(category);
                return Ok(new ApiResponse<CategoryCreateDto>(true, "Category created successfully.", created));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to create category: {ex.Message}"));
            }
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateCategory(int id, [FromBody] Category category)
        {
            if (id != category.Id)
                return BadRequest(new ApiResponse<object>(false, "Category ID mismatch."));

            try
            {
                var updated = await _categoryService.UpdateCategoryAsync(category);
                if (updated == null)
                    return NotFound(new ApiResponse<object>(false, "Category not found."));

                return Ok(new ApiResponse<Category>(true, "Category updated successfully.", updated));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to update category: {ex.Message}"));
            }
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteCategory(int id)
        {
            try
            {
                var deleted = await _categoryService.DeleteCategoryAsync(id);
                if (!deleted)
                    return NotFound(new ApiResponse<object>(false, "Category not found."));

                return Ok(new ApiResponse<object>(true, "Category deleted successfully."));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to delete category: {ex.Message}"));
            }
        }
    }
}