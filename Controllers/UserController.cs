using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class UserController : ControllerBase
    {
        private readonly IUserAddressService _userAddressService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _db;

        public UserController(
            IUserAddressService userAddressService,
            UserManager<ApplicationUser> userManager,
            ApplicationDbContext db)
        {
            _userAddressService = userAddressService;
            _userManager = userManager;
            _db = db;
        }

        // GET: api/user/profile
        [HttpGet("profile")]
        public async Task<IActionResult> GetProfile()
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return NotFound(new ApiResponse<string>(false, "User not found"));

            var roles = await _userManager.GetRolesAsync(user);
            var seller = await _db.Sellers
                .AsNoTracking()
                .Include(s => s.AllowedSections)
                    .ThenInclude(ss => ss.Section)
                .FirstOrDefaultAsync(s => s.UserId == user.Id);

            bool isAdmin = roles.Any(r => r.Equals("Admin", StringComparison.OrdinalIgnoreCase));
            bool isSeller = roles.Any(r => r.Equals("Seller", StringComparison.OrdinalIgnoreCase)) || (seller != null && seller.IsApproved);
            bool isRider = roles.Any(r => r.Equals("Rider", StringComparison.OrdinalIgnoreCase));
            string primaryRole = isAdmin ? "Admin" : isSeller ? "Seller" : isRider ? "Rider" : "Customer";

            var allowedSections = seller?.AllowedSections
                .Where(ss => ss.Section != null && ss.Section.IsActive)
                .Select(ss => new { ss.Section!.Id, ss.Section.Name, ss.Section.Slug })
                .ToList();

            var profile = new
            {
                id = user.Id,
                name = user.Name ?? user.UserName,
                email = user.Email,
                phoneNumber = user.PhoneNumber,
                roles,
                primaryRole,
                isAdmin,
                isSeller,
                isRider,
                hasSellerProfile = seller != null,
                isSellerApproved = seller?.IsApproved ?? false,
                storeName = seller?.StoreName,
                allowedSections
            };

            return Ok(new ApiResponse<object>(true, "Profile retrieved successfully", profile));
        }

        // PUT: api/user/profile
        [HttpPut("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UserProfileUpdateDto dto)
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return NotFound(new ApiResponse<string>(false, "User not found"));

            if (!string.IsNullOrWhiteSpace(dto.Name)) user.Name = dto.Name;
            if (!string.IsNullOrWhiteSpace(dto.Email)) user.Email = dto.Email;
            if (!string.IsNullOrWhiteSpace(dto.PhoneNumber)) user.PhoneNumber = dto.PhoneNumber;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return BadRequest(new ApiResponse<string>(false, string.Join(", ", result.Errors.Select(e => e.Description))));

            return Ok(new ApiResponse<string>(true, "Profile updated successfully"));
        }

        // POST: api/user/{userId}/addresses
        [HttpPost("{userId}/addresses")]
        public async Task<IActionResult> CreateAddress(string userId, [FromBody] CreateUserAddressDto dto)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            if (!ModelState.IsValid)
                return BadRequest(new ApiResponse<string>(false, "Invalid input data"));

            var addressId = await _userAddressService.CreateAddressAsync(dto, userId);
            var response = new ApiResponse<int>(true, "Address created successfully", addressId);
            return Ok(response);
        }

        // GET: api/user/{userId}
        [HttpPost("{userId}", Name = "GetUserAddress-byId")]
        [ActionName("GetUserAddress-ById")]
        public async Task<IActionResult> GetAddressById(string userId)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            var address = await _userAddressService.GetAddressByIdAsync(userId);
            if (address == null)
                return NotFound(new ApiResponse<string>(false, "Address not found"));

            return Ok(new ApiResponse<UserAddressDto>(true, "Address retrieved successfully", address));
        }

        [AllowAnonymous]
        [HttpPost("GetUserAddress", Name = "GetUserAddress")]
        public async Task<IActionResult> GetAddressById()
        {
            string? userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (string.IsNullOrEmpty(userId))
                return Ok(new ApiResponse<UserAddressDto?>(true, "No address configured yet (Guest)", null));

            var address = await _userAddressService.GetAddressByIdAsync(userId);
            if (address == null)
                return Ok(new ApiResponse<UserAddressDto?>(true, "No address configured yet", null));

            return Ok(new ApiResponse<UserAddressDto>(true, "Address retrieved successfully", address));
        }

        // POST: api/user/save-address
        [HttpPost("save-address")]
        [HttpPost("address")]
        public async Task<IActionResult> SaveAddress([FromBody] CreateUserAddressDto dto)
        {
            string userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Unauthorized(new ApiResponse<string>(false, "User is not authenticated"));

            if (dto.DeliveryPointId <= 0)
                return BadRequest(new ApiResponse<string>(false, "Please select an allowed delivery point"));

            var existing = await _userAddressService.GetAddressByIdAsync(userId);
            if (existing == null)
            {
                await _userAddressService.CreateAddressAsync(dto, userId);
            }
            else
            {
                await _userAddressService.UpdateAddressAsync(dto, userId);
            }

            return Ok(new ApiResponse<string>(true, "Address saved successfully"));
        }
        // PUT: api/user/{userId}/addresses
        [HttpPut("{userId}/addresses")]
        public async Task<IActionResult> UpdateAddress(string userId, [FromBody] CreateUserAddressDto dto)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            if (!ModelState.IsValid)
                return BadRequest(new ApiResponse<string>(false, "Invalid input data"));

            await _userAddressService.UpdateAddressAsync(dto, userId);
            return Ok(new ApiResponse<string>(true, "Address updated successfully"));
        }

        // DELETE: api/user/{userId}/addresses/{id}
        [HttpDelete("{userId}/addresses/{id}")]
        public async Task<IActionResult> DeleteAddress(string userId, int id)
        {
            string? currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId != currentUserId && !User.IsInRole("Admin"))
                return Forbid();

            await _userAddressService.DeleteAddressAsync(id, userId);
            return Ok(new ApiResponse<string>(true, "Address deleted successfully"));
        }
    }

}
