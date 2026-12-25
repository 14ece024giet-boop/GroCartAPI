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
    public class BrandController : ControllerBase
    {
        private readonly IBrandService _brandService;

        public BrandController(IBrandService brandService)
        {
            _brandService = brandService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAllBrands()
        {
            try
            {
                var brands = await _brandService.GetAllBrandsAsync();
                return Ok(new ApiResponse<IEnumerable<Brand>>(true, "Brands retrieved successfully.", brands));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to get brands: {ex.Message}"));
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetBrandById(int id)
        {
            try
            {
                var brand = await _brandService.GetBrandByIdAsync(id);
                if (brand == null)
                    return NotFound(new ApiResponse<object>(false, "Brand not found."));

                return Ok(new ApiResponse<Brand>(true, "Brand retrieved successfully.", brand));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to get brand: {ex.Message}"));
            }
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> CreateBrand([FromBody] BrandCreateDto brand)
        {
            try
            {
                var created = await _brandService.CreateBrandAsync(brand);
                return Ok(new ApiResponse<BrandCreateDto>(true, "Brand created successfully.", created));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to create brand: {ex.Message}"));
            }
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> UpdateBrand(int id, [FromBody] Brand brand)
        {
            if (id != brand.Id)
                return BadRequest(new ApiResponse<object>(false, "Brand ID mismatch."));

            try
            {
                var updated = await _brandService.UpdateBrandAsync(brand);
                if (updated == null)
                    return NotFound(new ApiResponse<object>(false, "Brand not found."));

                return Ok(new ApiResponse<Brand>(true, "Brand updated successfully.", updated));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to update brand: {ex.Message}"));
            }
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> DeleteBrand(int id)
        {
            try
            {
                var deleted = await _brandService.DeleteBrandAsync(id);
                if (!deleted)
                    return NotFound(new ApiResponse<object>(false, "Brand not found."));

                return Ok(new ApiResponse<object>(true, "Brand deleted successfully."));
            }
            catch (Exception ex)
            {
                return StatusCode(StatusCodes.Status500InternalServerError,
                    new ApiResponse<object>(false, $"Failed to delete brand: {ex.Message}"));
            }
        }

    }
}
