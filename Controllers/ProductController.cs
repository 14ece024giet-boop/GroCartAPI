using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductController : ControllerBase
    {
        private readonly IProductService _service;

        public ProductController(IProductService service)
        {
            _service = service;
        }

        // 🔥 HOME SCREEN API
        [HttpGet("home-screen")]
        public async Task<IActionResult> GetHomeScreenProducts()
        {
            var bestSelling = await _service.GetProductsAsync(new ProductQuery { IsBestSelling = true });
            var exclusive = await _service.GetProductsAsync(new ProductQuery { IsExclusive = true });

            return Ok(new ApiResponse<object>(true, "Home products fetched successfully", new
            {
                bestSellingItems = bestSelling,
                exclusiveItems = exclusive
            }));
        }

        // 🔥 ONE API FOR EVERYTHING
        [HttpGet]
        public async Task<IActionResult> GetProducts([FromQuery] ProductQuery query)
        {
            var result = await _service.GetProductsAsync(query);
            return Ok(new ApiResponse<List<ProductListItemDto>>(true, "Products fetched successfully", result));
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Create(ProductCreateDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized("User not authenticated.");

            var result = await _service.CreateProductAsync(dto, userId);
            return Ok(result);
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _service.DeleteProductAsync(id);
            if (!deleted) return NotFound();

            return Ok("Deleted");
        }
    }
}