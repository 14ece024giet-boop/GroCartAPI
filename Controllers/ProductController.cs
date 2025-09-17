using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Service;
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
        private readonly ICheckoutService _checkoutService;

        public ProductController(IProductService productService , ICheckoutService checkoutService)
        {
            _productService = productService;
            _checkoutService = checkoutService;
        }


        [HttpPost("home-screen")]
        public async Task<IActionResult> GetHomeScreenData()
        {
            var data = await _productService.GetHomeScreenDataAsync();

            var response = new ApiResponse<HomeScreenResponseDto>(
                success: true,
                message: "Home screen products loaded with possible partial data.",
                data: data
            );

            return Ok(response);
        }

        //[HttpPost("upload-image")]
        //public async Task<IActionResult> UploadImage(IFormFile file)
        //{
        //    if (file == null || file.Length == 0)
        //        return BadRequest("No file uploaded.");

        //    var imageUrl = await _blobStorageService.UploadImageAsync(file);
        //    return Ok(new { imageUrl });
        //}

        [HttpPost]
        public async Task<IActionResult> CreateProduct([FromBody] ProductCreateDto product)
        {
            try
            {
                var createdProduct = await _productService.CreateProductAsync(product);

                var response = new ApiResponse<ProductCreateDto>(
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

                var response = new ApiResponse<IEnumerable<ProductResponseDto>>(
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

        [HttpPost("get-by-id")]
        public async Task<IActionResult> GetProductById([FromBody] int productId)
        {
            try
            {
                var product = await _productService.GetProductByIdAsync(productId);
                if (product == null)
                {
                    var notFoundResponse = new ApiResponse<object>(
                        success: false,
                        message: "Product not found."
                    );
                    return NotFound(notFoundResponse);
                }

                var response = new ApiResponse<ProductDetailsDTO>(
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

        [HttpPost("get-exclusive")]
        public async Task<IActionResult> GetExclusiveProducts()
        {
            try
            {
                var products = await _productService.GetExclusiveProductsAsync();

                var response = new ApiResponse<IEnumerable<ProductListItemDto>>(
                    success: true,
                    message: "Exclusive products retrieved successfully.",
                    data: products
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                var response = new ApiResponse<object>(
                    success: false,
                    message: $"Failed to get exclusive products: {ex.Message}"
                );
                return StatusCode(StatusCodes.Status500InternalServerError, response);
            }
        }

        [HttpPost("get-best-selling")]
        public async Task<IActionResult> GetBestSellingProducts()
        {
            try
            {
                var products = await _productService.GetBestSellingProductsAsync();

                var response = new ApiResponse<IEnumerable<ProductListItemDto>>(
                    success: true,
                    message: "Best selling products retrieved successfully.",
                    data: products
                );

                return Ok(response);
            }
            catch (Exception ex)
            {
                var response = new ApiResponse<object>(
                    success: false,
                    message: $"Failed to get best selling products: {ex.Message}"
                );
                return StatusCode(StatusCodes.Status500InternalServerError, response);
            }
        }

        [HttpPost("get-by-ids")]
        public async Task<IActionResult> GetProductsByIds([FromBody] GetProductsByIdsRequestDto request)
        {
            if (request?.Ids == null || request.Ids.Count == 0)
            {
                return BadRequest(new ApiResponse<string>(false, "No product IDs provided", null));
            }

            var products = await _productService.GetProductsByIdsAsync(request.Ids);
            return Ok(new ApiResponse<List<ProductListItemDto>>(true, "Products fetched", products));
        }

        [HttpPost("summary")]
        public async Task<IActionResult> GetCheckoutSummary([FromBody] CheckoutSummaryRequestDto request)
        {
            if (request == null || request.CartItems == null || !request.CartItems.Any())
            {
                return BadRequest(new ApiResponse<CheckoutSummaryDto>(false, "Cart items are required", null));
            }

            var summary = await _checkoutService.CalculateSummaryAsync(request);
            return Ok(new ApiResponse<CheckoutSummaryDto>(true, "Summary calculated", summary));
        }
    }
}
