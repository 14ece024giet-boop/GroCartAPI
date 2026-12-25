using System.Security.Claims;
using GroCartAPI.Database;
using GroCartAPI.Helper;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Controllers
{
    public class UpsertSectionDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? IconName { get; set; }
        public int DisplayOrder { get; set; } = 1;
        public bool IsActive { get; set; } = true;
    }

    [ApiController]
    [Route("api/[controller]")]
    public class SectionController : ControllerBase
    {
        private readonly ApplicationDbContext _db;

        public SectionController(ApplicationDbContext db)
        {
            _db = db;
        }

        [HttpGet]
        public async Task<IActionResult> GetAll([FromQuery] bool includeInactive = false, CancellationToken ct = default)
        {
            var query = _db.Sections.AsNoTracking().Include(s => s.Categories).AsQueryable();
            if (!includeInactive)
            {
                query = query.Where(s => s.IsActive);
            }

            var sections = await query
                .OrderBy(s => s.DisplayOrder)
                .ThenBy(s => s.Name)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Slug,
                    s.Description,
                    s.IconName,
                    s.DisplayOrder,
                    s.IsActive,
                    Categories = s.Categories
                        .OrderBy(c => c.Name)
                        .Select(c => new { c.Id, c.Name, c.SectionId })
                        .ToList()
                })
                .ToListAsync(ct);

            return Ok(new ApiResponse<object>(true, "Sections retrieved successfully.", sections));
        }

        [HttpGet("{id}/categories")]
        public async Task<IActionResult> GetCategoriesBySection(int id, CancellationToken ct = default)
        {
            var categories = await _db.Categories
                .AsNoTracking()
                .Where(c => c.SectionId == id)
                .OrderBy(c => c.Name)
                .Select(c => new { c.Id, c.Name, c.SectionId })
                .ToListAsync(ct);

            return Ok(new ApiResponse<object>(true, "Section categories retrieved successfully.", categories));
        }

        /// <summary>
        /// Returns ONLY the Sections and Categories that Admin has allowed for the currently logged-in Seller.
        /// </summary>
        [HttpGet("my-allowed")]
        [Authorize(Roles = "Seller,Admin")]
        public async Task<IActionResult> GetMyAllowedSections(CancellationToken ct = default)
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrWhiteSpace(userId))
                return Unauthorized(new ApiResponse<object>(false, "User not authenticated."));

            var seller = await _db.Sellers
                .AsNoTracking()
                .Include(s => s.AllowedSections)
                .ThenInclude(ss => ss.Section!)
                .ThenInclude(sec => sec.Categories)
                .FirstOrDefaultAsync(s => s.UserId == userId, ct);

            if (seller == null)
            {
                return Ok(new ApiResponse<object>(true, "No seller profile found for user.", new
                {
                    hasSellerProfile = false,
                    allowedSections = Array.Empty<object>(),
                    allowedCategories = Array.Empty<object>()
                }));
            }

            var allowedSections = seller.AllowedSections
                .Where(ss => ss.Section != null && ss.Section.IsActive)
                .Select(ss => ss.Section!)
                .OrderBy(s => s.DisplayOrder)
                .ThenBy(s => s.Name)
                .Select(s => new
                {
                    s.Id,
                    s.Name,
                    s.Slug,
                    s.Description,
                    s.IconName,
                    Categories = s.Categories
                        .OrderBy(c => c.Name)
                        .Select(c => new { c.Id, c.Name, SectionId = s.Id, SectionName = s.Name })
                        .ToList()
                })
                .ToList();

            var allowedCategories = allowedSections
                .SelectMany(s => s.Categories)
                .OrderBy(c => c.Name)
                .ToList();

            return Ok(new ApiResponse<object>(true, "Allowed seller sections retrieved.", new
            {
                hasSellerProfile = true,
                sellerId = seller.Id,
                seller.StoreName,
                seller.IsApproved,
                allowedSections,
                allowedCategories
            }));
        }

        [HttpPost]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Create([FromBody] UpsertSectionDto dto, CancellationToken ct = default)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new ApiResponse<object>(false, "Section name is required."));

            string name = dto.Name.Trim();
            string slug = CatalogNormalizationHelper.NormalizeKey(name).Replace(" ", "-");

            bool exists = await _db.Sections.AnyAsync(s => s.Slug == slug || s.Name.ToLower() == name.ToLower(), ct);
            if (exists)
                return Conflict(new ApiResponse<object>(false, $"Section '{name}' already exists."));

            var section = new Section
            {
                Name = name,
                Slug = slug,
                Description = dto.Description?.Trim(),
                IconName = dto.IconName?.Trim(),
                DisplayOrder = dto.DisplayOrder > 0 ? dto.DisplayOrder : 10,
                IsActive = dto.IsActive,
                CreatedAt = DateTime.UtcNow
            };

            _db.Sections.Add(section);
            await _db.SaveChangesAsync(ct);

            return Ok(new ApiResponse<Section>(true, "Section created successfully.", section));
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Update(int id, [FromBody] UpsertSectionDto dto, CancellationToken ct = default)
        {
            var section = await _db.Sections.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (section == null)
                return NotFound(new ApiResponse<object>(false, "Section not found."));

            if (!string.IsNullOrWhiteSpace(dto.Name))
            {
                section.Name = dto.Name.Trim();
                section.Slug = CatalogNormalizationHelper.NormalizeKey(section.Name).Replace(" ", "-");
            }

            section.Description = dto.Description?.Trim();
            section.IconName = dto.IconName?.Trim();
            section.DisplayOrder = dto.DisplayOrder;
            section.IsActive = dto.IsActive;

            await _db.SaveChangesAsync(ct);
            return Ok(new ApiResponse<Section>(true, "Section updated successfully.", section));
        }
    }
}
