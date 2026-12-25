using GroCartAPI.Service;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [ApiController]
    [Route("api/ai/catalog")]
    [Authorize(Roles = "Seller,Admin")]
    public class AiCatalogController : ControllerBase
    {
        private readonly IAiProductCatalogService _aiService;

        public AiCatalogController(IAiProductCatalogService aiService)
        {
            _aiService = aiService;
        }

        /// <summary>
        /// ?? Snap & Extract: Takes a phone camera photo of any packet & auto-extracts Title, Brand, Pack Size, MRP & HD photo!
        /// </summary>
        [HttpPost("analyze-photo")]
        public async Task<IActionResult> AnalyzePhoto([FromForm] IFormFile? file, [FromForm] IFormFile? image)
        {
            var uploadedFile = file ?? image;
            if (uploadedFile == null || uploadedFile.Length == 0)
                return BadRequest(new { success = false, message = "Please upload a valid product image file." });

            using var ms = new MemoryStream();
            await uploadedFile.CopyToAsync(ms);
            byte[] bytes = ms.ToArray();

            var result = await _aiService.AnalyzeProductPhotoAsync(bytes, uploadedFile.ContentType);
            if (!result.Success)
            {
                return Ok(new { success = false, message = "AI could not process the photo. You can enter details manually.", data = result });
            }

            return Ok(new { success = true, message = "Product analyzed successfully with Gemini AI! ??", data = result });
        }

        /// <summary>
        /// ? AI Smart Suggest: Enter a rough product name & AI auto-discovers the official HD image & metadata!
        /// </summary>
        [HttpGet("smart-suggest")]
        public async Task<IActionResult> SmartSuggest([FromQuery] string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return BadRequest(new { success = false, message = "Please provide a product search query." });

            var result = await _aiService.FindProductImageAndDetailsAsync(query);
            return Ok(new { success = result.Success, message = result.Success ? "AI match found!" : "No AI match", data = result });
        }
    }
}
