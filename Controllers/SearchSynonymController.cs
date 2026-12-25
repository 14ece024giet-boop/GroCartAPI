using GroCartAPI.IService;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class SearchSynonymController : ControllerBase
    {
        private readonly ISearchSynonymService _synonymService;

        public SearchSynonymController(ISearchSynonymService synonymService)
        {
            _synonymService = synonymService;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            var synonyms = await _synonymService.GetAllSynonymsAsync();
            return Ok(new { success = true, data = synonyms });
        }

        [HttpGet("expand")]
        public async Task<IActionResult> Expand([FromQuery] string query)
        {
            var terms = await _synonymService.ExpandSearchTermsAsync(query);
            return Ok(new { success = true, data = terms });
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create([FromBody] CreateSynonymRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.Keyword) || string.IsNullOrWhiteSpace(request.Synonyms))
            {
                return BadRequest(new { success = false, message = "Keyword and synonyms are required." });
            }

            var created = await _synonymService.AddSynonymAsync(request.Keyword, request.Synonyms);
            return Ok(new { success = true, message = "Synonym added successfully.", data = created });
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, [FromBody] UpdateSynonymRequest request)
        {
            var updated = await _synonymService.UpdateSynonymAsync(id, request.Keyword, request.Synonyms, request.IsActive);
            if (updated == null)
            {
                return NotFound(new { success = false, message = "Synonym not found." });
            }

            return Ok(new { success = true, message = "Synonym updated successfully.", data = updated });
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Delete(int id)
        {
            var success = await _synonymService.DeleteSynonymAsync(id);
            if (!success)
            {
                return NotFound(new { success = false, message = "Synonym not found." });
            }

            return Ok(new { success = true, message = "Synonym deleted successfully." });
        }
    }

    public class CreateSynonymRequest
    {
        public string Keyword { get; set; } = string.Empty;
        public string Synonyms { get; set; } = string.Empty;
    }

    public class UpdateSynonymRequest
    {
        public string Keyword { get; set; } = string.Empty;
        public string Synonyms { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }
}
