using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class ProductController : ControllerBase
    {
        private readonly IProductService _productService;

        public ProductController(IProductService productService)
        {
            _productService = productService;
        }

        [HttpPost]
        public async Task<IActionResult> CreateProduct([FromBody] Product product)
        {
            try
            {
                var createdProduct = await _productService.CreateProductAsync(product);

                var response = new ApiResponse<Product>(
                    success: true,
                    message: "Product created successfully.",
                    data: createdProduct
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                var response = new ApiResponse<object>(
                    success: false,
                    message: $"Failed to create product: {ex.Message}"
                );
                return StatusCode(StatusCodes.Status500InternalServerError, response);
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateProduct(int id, [FromBody] Product product)
        {
            if (id != product.Id)
            {
                return BadRequest(new ApiResponse<object>(false, "Product ID mismatch."));
            }

            try
            {
                var updatedProduct = await _productService.UpdateProductAsync(product);
                if (updatedProduct == null)
                    return NotFound(new ApiResponse<object>(false, "Product not found."));

                var response = new ApiResponse<Product>(
                    success: true,
                    message: "Product updated successfully.",
                    data: updatedProduct
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                var response = new ApiResponse<object>(
                    success: false,
                    message: $"Failed to update product: {ex.Message}"
                );
                return StatusCode(StatusCodes.Status500InternalServerError, response);
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteProduct(int id)
        {
            try
            {
                var deleted = await _productService.DeleteProductAsync(id);
                if (!deleted)
                    return NotFound(new ApiResponse<object>(false, "Product not found."));

                var response = new ApiResponse<object>(
                    success: true,
                    message: "Product deleted successfully."
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                var response = new ApiResponse<object>(
                    success: false,
                    message: $"Failed to delete product: {ex.Message}"
                );
                return StatusCode(StatusCodes.Status500InternalServerError, response);
            }
        }

            [HttpGet]
        public async Task<IActionResult> GetAllProducts()
        {
            try
            {
                var products = await _productService.GetAllProductsAsync();

                var response = new ApiResponse<IEnumerable<Product>>(
                    success: true,
                    message: "Products retrieved successfully.",
                    data: products
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                var response = new ApiResponse<object>(
                    success: false,
                    message: $"Failed to get products: {ex.Message}"
                );
                return StatusCode(StatusCodes.Status500InternalServerError, response);
            }
        }

        [HttpGet("{id}")]
        public async Task<IActionResult> GetProductById(int id)
        {
            try
            {
                var product = await _productService.GetProductByIdAsync(id);
                if (product == null)
                {
                    var notFoundResponse = new ApiResponse<object>(
                        success: false,
                        message: "Product not found."
                    );
                    return NotFound(notFoundResponse);
                }

                var response = new ApiResponse<Product>(
                    success: true,
                    message: "Product retrieved successfully.",
                    data: product
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                var response = new ApiResponse<object>(
                    success: false,
                    message: $"Failed to get product: {ex.Message}"
                );
                return StatusCode(StatusCodes.Status500InternalServerError, response);
            }
        }


    }
}
