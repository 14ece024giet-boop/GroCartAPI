using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace GroCartAPI.Controllers
{
    public class ApproveSellerWithSectionsRequest
    {
        public List<int>? AllowedSectionIds { get; set; }
    }

    public class UpdateSellerSectionsRequest
    {
        public List<int> SectionIds { get; set; } = new();
    }

    public class UpdateUserRolesRequest
    {
        public List<string> Roles { get; set; } = new();
        public string? StoreName { get; set; }
        public List<int>? AllowedSectionIds { get; set; }
    }

    public class UpdateSellerLocationRequest
    {
        public string? Address { get; set; }
        public string? PinCode { get; set; }
        public string? City { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public decimal? DeliveryRadiusKm { get; set; }
        public bool RestrictToAllowedZones { get; set; }
        public List<int>? AllowedDeliveryPointIds { get; set; }
    }

    [Route("api/admin/sellers")]
    [ApiController]
    [Authorize(Roles = "Admin")]
    public class AdminSellerController : ControllerBase
    {
        private readonly ISellerService _sellerService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _db;

        public AdminSellerController(
            ISellerService sellerService,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext db)
        {
            _sellerService = sellerService;
            _userManager = userManager;
            _roleManager = roleManager;
            _db = db;
        }

        // 🔹 Get all sellers with their Admin-allowed Sections
        [HttpGet]
        public async Task<IActionResult> GetAllSellers()
        {
            var sellers = await _sellerService.GetAllSellersAsync();
            return Ok(new ApiResponse<object>(true, "Sellers retrieved successfully.", sellers));
        }

        // 🔹 Get all pending sellers
        [HttpGet("pending")]
        public async Task<IActionResult> GetPendingSellers()
        {
            var sellers = await _sellerService.GetPendingSellersAsync();
            return Ok(sellers);
        }

        // 🔹 Approve a seller and assign allowed Sections (e.g., [1] for Grocery only)
        [HttpPut("approve/{sellerId}")]
        public async Task<IActionResult> ApproveSeller(
            Guid sellerId,
            [FromBody] ApproveSellerWithSectionsRequest? request = null)
        {
            var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (string.IsNullOrEmpty(adminId))
                return Unauthorized("Admin not authenticated.");

            var result = await _sellerService.ApproveSellerAsync(sellerId, adminId, request?.AllowedSectionIds);

            if (!result)
                return NotFound("Seller not found.");

            return Ok(new { success = true, Message = "Seller approved and section permissions applied." });
        }

        // 🔹 Grant / restrict which Sections a Seller can sell in
        [HttpPut("{sellerId}/sections")]
        public async Task<IActionResult> UpdateSellerAllowedSections(
            Guid sellerId,
            [FromBody] UpdateSellerSectionsRequest request)
        {
            var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            if (string.IsNullOrEmpty(adminId))
                return Unauthorized("Admin not authenticated.");

            var ok = await _sellerService.SetSellerAllowedSectionsAsync(sellerId, request?.SectionIds ?? new List<int>(), adminId);
            if (!ok)
                return NotFound(new ApiResponse<object>(false, "Seller not found."));

            return Ok(new ApiResponse<object>(true, "Seller allowed sections updated successfully."));
        }

        // 🔹 Configure store coordinates, PIN code, DeliveryRadiusKm, and allowed locality zones
        [HttpPut("{sellerId}/location")]
        public async Task<IActionResult> UpdateSellerLocation(
            Guid sellerId,
            [FromBody] UpdateSellerLocationRequest request,
            CancellationToken ct)
        {
            var adminId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var seller = await _db.Sellers
                .Include(s => s.AllowedZones)
                .FirstOrDefaultAsync(s => s.Id == sellerId, ct);
            if (seller == null)
                return NotFound(new ApiResponse<object>(false, "Seller not found."));

            if (request.DeliveryRadiusKm.HasValue && request.DeliveryRadiusKm.Value < 0)
                return BadRequest(new ApiResponse<object>(false, "DeliveryRadiusKm cannot be negative."));

            if (!string.IsNullOrWhiteSpace(request.Address)) seller.Address = request.Address.Trim();
            seller.PinCode = request.PinCode?.Trim();
            seller.City = request.City?.Trim();
            seller.Latitude = request.Latitude;
            seller.Longitude = request.Longitude;
            seller.DeliveryRadiusKm = request.DeliveryRadiusKm;
            seller.RestrictToAllowedZones = request.RestrictToAllowedZones;

            if (request.AllowedDeliveryPointIds != null)
            {
                _db.SellerDeliveryZones.RemoveRange(seller.AllowedZones);
                var validPointIds = await _db.DeliveryPointAddresses
                    .Where(dp => request.AllowedDeliveryPointIds.Contains(dp.Id))
                    .Select(dp => dp.Id)
                    .ToListAsync(ct);

                foreach (var dpId in validPointIds.Distinct())
                {
                    _db.SellerDeliveryZones.Add(new SellerDeliveryZone
                    {
                        SellerId = seller.Id,
                        DeliveryPointId = dpId,
                        AllowedAt = DateTime.UtcNow,
                        AllowedBy = adminId
                    });
                }
            }

            await _db.SaveChangesAsync(ct);
            return Ok(new ApiResponse<object>(true, "Seller location & delivery zone rules updated successfully."));
        }

        // 🔹 List users & their assigned Identity roles (Admin role-management)
        [HttpGet("users")]
        public async Task<IActionResult> GetAllUsersWithRoles(CancellationToken ct)
        {
            var users = await _db.Users.AsNoTracking().ToListAsync(ct);
            var sellersByUser = await _db.Sellers.AsNoTracking()
                .ToDictionaryAsync(s => s.UserId, s => new { s.StoreName, s.IsApproved }, ct);

            var list = new List<object>();
            foreach (var u in users)
            {
                var roles = await _userManager.GetRolesAsync(u);
                sellersByUser.TryGetValue(u.Id, out var seller);
                list.Add(new
                {
                    id = u.Id,
                    name = u.Name ?? u.UserName,
                    phoneNumber = u.PhoneNumber,
                    email = u.Email,
                    roles,
                    storeName = seller?.StoreName,
                    isSellerApproved = seller?.IsApproved ?? false
                });
            }

            return Ok(new ApiResponse<object>(true, "Users retrieved successfully.", list));
        }

        // 🔹 Assign roles (Admin, Seller, Rider, Customer) to a user
        [HttpPut("users/{userId}/roles")]
        public async Task<IActionResult> UpdateUserRoles(string userId, [FromBody] UpdateUserRolesRequest request)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return NotFound(new ApiResponse<object>(false, "User not found."));

            string[] allowedRoles = { "Admin", "Seller", "Rider", "Customer" };
            var requestedRoles = (request?.Roles ?? new List<string>())
                .Select(r => allowedRoles.FirstOrDefault(a => a.Equals(r?.Trim(), StringComparison.OrdinalIgnoreCase)))
                .Where(r => r != null)
                .Cast<string>()
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (requestedRoles.Count == 0)
                requestedRoles.Add("Customer");

            foreach (var role in requestedRoles)
            {
                if (!await _roleManager.RoleExistsAsync(role))
                    await _roleManager.CreateAsync(new IdentityRole(role));
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            var toRemove = currentRoles.Except(requestedRoles, StringComparer.OrdinalIgnoreCase).ToList();
            var toAdd = requestedRoles.Except(currentRoles, StringComparer.OrdinalIgnoreCase).ToList();

            if (toRemove.Count > 0)
                await _userManager.RemoveFromRolesAsync(user, toRemove);
            if (toAdd.Count > 0)
                await _userManager.AddToRolesAsync(user, toAdd);

            // If user is promoted to Seller and doesn't have a Seller store yet, auto-create an approved store
            if (requestedRoles.Any(r => r.Equals("Seller", StringComparison.OrdinalIgnoreCase)))
            {
                var existingSeller = await _db.Sellers.FirstOrDefaultAsync(s => s.UserId == user.Id);
                if (existingSeller == null)
                {
                    var hubPoint = await _db.DeliveryPointAddresses
                        .AsNoTracking()
                        .OrderBy(dp => dp.Id)
                        .FirstOrDefaultAsync();

                    var newSeller = new Seller
                    {
                        Id = Guid.NewGuid(),
                        UserId = user.Id,
                        StoreName = !string.IsNullOrWhiteSpace(request?.StoreName)
                            ? request.StoreName.Trim()
                            : $"{user.Name ?? user.PhoneNumber ?? "Partner"}'s Store",
                        PhoneNumber = user.PhoneNumber,
                        PinCode = hubPoint?.PinCode ?? "583275",
                        City = hubPoint?.City ?? "Township Hub",
                        Latitude = hubPoint?.Latitude ?? 15.1745,
                        Longitude = hubPoint?.Longitude ?? 76.6490,
                        IsApproved = true,
                        ApprovedAt = DateTime.UtcNow,
                        ApprovedBy = User.FindFirstValue(ClaimTypes.NameIdentifier)
                    };
                    _db.Sellers.Add(newSeller);
                    await _db.SaveChangesAsync();

                    var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Admin";
                    await _sellerService.ApproveSellerAsync(newSeller.Id, adminId, request?.AllowedSectionIds);
                }
                else if (!existingSeller.IsApproved)
                {
                    var adminId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "Admin";
                    await _sellerService.ApproveSellerAsync(existingSeller.Id, adminId, request?.AllowedSectionIds);
                }
            }

            var finalRoles = await _userManager.GetRolesAsync(user);
            return Ok(new ApiResponse<object>(true, "User roles updated successfully.", new { userId = user.Id, roles = finalRoles }));
        }
    }
}