using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductController : ControllerBase
    {
        private readonly IProductService _service;
        private readonly ApplicationDbContext _db;

        public ProductController(IProductService service, ApplicationDbContext db)
        {
            _service = service;
            _db = db;
        }

        // 🔥 HOME SCREEN API WITH RICH MULTI-CATEGORY SECTIONS
        [HttpGet("home-screen")]
        public async Task<IActionResult> GetHomeScreenProducts()
        {
            var bestSelling = await _service.GetProductsAsync(new ProductQuery { IsBestSelling = true, Take = 20 });
            var exclusive = await _service.GetProductsAsync(new ProductQuery { IsExclusive = true, Take = 20 });
            
            var dairy = await _service.GetProductsAsync(new ProductQuery { SearchTerm = "Milk", Take = 15 });
            if (dairy.Count == 0) dairy = await _service.GetProductsAsync(new ProductQuery { CategoryId = 1, Take = 15 });

            var snacks = await _service.GetProductsAsync(new ProductQuery { SearchTerm = "Chips", Take = 15 });
            if (snacks.Count == 0) snacks = await _service.GetProductsAsync(new ProductQuery { CategoryId = 4, Take = 15 });

            var staples = await _service.GetProductsAsync(new ProductQuery { SearchTerm = "Atta", Take = 15 });
            if (staples.Count == 0) staples = await _service.GetProductsAsync(new ProductQuery { CategoryId = 3, Take = 15 });

            var instant = await _service.GetProductsAsync(new ProductQuery { SearchTerm = "Noodles", Take = 15 });
            if (instant.Count == 0) instant = await _service.GetProductsAsync(new ProductQuery { CategoryId = 7, Take = 15 });

            return Ok(new ApiResponse<object>(true, "Home products fetched successfully", new
            {
                bestSellingItems = bestSelling,
                exclusiveItems = exclusive,
                dairyItems = dairy,
                snackItems = snacks,
                stapleItems = staples,
                instantItems = instant
            }));
        }

        // 🔍 SINGLE PRODUCT DETAILS BY ID
        [HttpGet("{id}")]
        public async Task<IActionResult> GetProductById(int id)
        {
            var product = await _service.GetProductByIdAsync(id);
            if (product == null)
                return NotFound(new ApiResponse<object>(false, "Product not found", null));

            return Ok(new ApiResponse<ProductDetailsDto>(true, "Product details fetched successfully", product));
        }

        // 🍞 FREQUENTLY BOUGHT TOGETHER SMART BUNDLE API
        [HttpGet("{id}/frequently-bought")]
        public async Task<IActionResult> GetFrequentlyBoughtBundle(int id)
        {
            var bundle = await _service.GetFrequentlyBoughtBundleAsync(id);
            if (bundle == null)
                return NotFound(new ApiResponse<object>(false, "Product not found", null));

            return Ok(new ApiResponse<FrequentlyBoughtBundleDto>(true, "Frequently bought bundle fetched successfully", bundle));
        }

        // 🔥 ONE API FOR EVERYTHING
        [HttpGet]
        public async Task<IActionResult> GetProducts([FromQuery] ProductQuery query)
        {
            var result = await _service.GetProductsAsync(query);
            return Ok(new ApiResponse<List<ProductListItemDto>>(true, "Products fetched successfully", result));
        }

        [HttpPost]
        [Authorize(Roles = "Seller,Admin")]
        public async Task<IActionResult> Create(ProductCreateDto dto)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized("User not authorized.");

            var result = await _service.CreateProductAsync(dto, userId);
            if (!result.Success && !result.AlreadyInStore)
                return StatusCode(StatusCodes.Status403Forbidden, result);

            return Ok(result);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Seller,Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized("User not authorized.");

            if (!User.IsInRole("Admin"))
            {
                var product = await _db.Products
                    .AsNoTracking()
                    .Include(p => p.Seller)
                    .FirstOrDefaultAsync(p => p.Id == id);
                if (product == null) return NotFound();
                if (product.Seller?.UserId != userId)
                    return Forbid();
            }

            var deleted = await _service.DeleteProductAsync(id);
            if (!deleted) return NotFound();

            return Ok("Deleted");
        }
    }
}