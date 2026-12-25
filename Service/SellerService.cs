using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public class SellerService : ISellerService
    {
        private readonly IOtpService _otpService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IGenericRepository<Seller> _sellerRepository;
        private readonly ApplicationDbContext _dbContext;

        public SellerService(
            IOtpService otpService,
            UserManager<ApplicationUser> userManager,
            IGenericRepository<Seller> sellerRepository,
            ApplicationDbContext dbContext)
        {
            _otpService = otpService;
            _userManager = userManager;
            _sellerRepository = sellerRepository;
            _dbContext = dbContext;
        }

        // Step 1: Send OTP
        public async Task<string> RegisterSellerAsync(SellerSignUpRequest request)
        {
            //await _otpService.SendOtpAsync(request.PhoneNumber);
            return "OTP sent successfully to your phone number.";
        }

        // Step 2: Verify OTP and Create Seller
        public async Task<Seller> VerifySellerOtpAsync(string phoneNumber,string otp,SellerOtpVerificationRequest request)
        {
            //var isValid = await _otpService.VerifyOtpAsync(phoneNumber, otp);
            //if (!isValid)
            //    throw new Exception("Invalid OTP.");

            // Create or fetch user
            var user = await _userManager.FindByNameAsync(phoneNumber);
            if (user == null)
            {
                user = new ApplicationUser
                {
                    IsPhoneVerified = true,
                    Name= request.Name,
                    UserName = request.PhoneNumber,
                    PhoneNumber = phoneNumber,
                    PhoneNumberConfirmed = true
                };

                var result = await _userManager.CreateAsync(user);
                if (!result.Succeeded)
                    throw new Exception(string.Join(", ", result.Errors.Select(e => e.Description)));
            }

            // Assign Seller role
            if (!await _userManager.IsInRoleAsync(user, "Seller"))
            {
                await _userManager.AddToRoleAsync(user, "Seller");
            }

            // Check if seller already exists
            var existingSeller = await _sellerRepository.GetAsync(
                s => s.UserId == user.Id,
                s => s);

            if (existingSeller.Any())
                throw new Exception("Seller already registered.");

            // Create seller
            var seller = new Seller
            {
                UserId = user.Id,
                StoreName = request.StoreName,
                Description = request.Description,
                Address = request.Address,
                PhoneNumber = phoneNumber,
                LogoUrl = request.LogoUrl,
                IsApproved = false
            };

            await _sellerRepository.AddAsync(seller);
            return seller;
        }

        public async Task<IEnumerable<SellerResponseDto>> GetPendingSellersAsync()
        {
            return await _dbContext.Sellers
                .AsNoTracking()
                .Include(s => s.AllowedSections)
                .ThenInclude(ss => ss.Section)
                .Where(s => !s.IsApproved)
                .Select(s => new SellerResponseDto
                {
                    Id = s.Id,
                    StoreName = s.StoreName,
                    PhoneNumber = s.PhoneNumber,
                    UserId = s.UserId,
                    IsApproved = s.IsApproved,
                    AllowedSections = s.AllowedSections
                        .Where(ss => ss.Section != null)
                        .Select(ss => new SellerSectionSummaryDto
                        {
                            Id = ss.Section!.Id,
                            Name = ss.Section.Name,
                            Slug = ss.Section.Slug
                        }).ToList()
                })
                .ToListAsync();
        }

        public async Task<bool> ApproveSellerAsync(Guid sellerId, string adminId, List<int>? allowedSectionIds = null)
        {
            var seller = await _dbContext.Sellers
                .Include(s => s.AllowedSections)
                .FirstOrDefaultAsync(s => s.Id == sellerId);
            if (seller == null)
                return false;

            if (!seller.IsApproved)
            {
                seller.IsApproved = true;
                seller.ApprovedAt = DateTime.UtcNow;
                seller.ApprovedBy = adminId;
                await _dbContext.SaveChangesAsync();
            }

            if (allowedSectionIds != null && allowedSectionIds.Count > 0)
            {
                await SetSellerAllowedSectionsAsync(sellerId, allowedSectionIds, adminId);
            }
            else if (seller.AllowedSections.Count == 0)
            {
                // Default new approved sellers to Grocery if Admin didn't pass explicit section IDs
                var defaultSection = await _dbContext.Sections.FirstOrDefaultAsync(s => s.Slug == "grocery")
                    ?? await _dbContext.Sections.OrderBy(s => s.DisplayOrder).FirstOrDefaultAsync();
                if (defaultSection != null)
                {
                    await SetSellerAllowedSectionsAsync(sellerId, new List<int> { defaultSection.Id }, adminId);
                }
            }

            return true;
        }

        public async Task<bool> SetSellerAllowedSectionsAsync(Guid sellerId, List<int> sectionIds, string adminId)
        {
            var seller = await _dbContext.Sellers.FirstOrDefaultAsync(s => s.Id == sellerId);
            if (seller == null) return false;

            var distinctIds = (sectionIds ?? new List<int>()).Distinct().ToList();
            var validSectionIds = await _dbContext.Sections
                .Where(s => distinctIds.Contains(s.Id) && s.IsActive)
                .Select(s => s.Id)
                .ToListAsync();

            var existing = await _dbContext.SellerSections
                .Where(ss => ss.SellerId == sellerId)
                .ToListAsync();
            _dbContext.SellerSections.RemoveRange(existing);

            foreach (var secId in validSectionIds)
            {
                _dbContext.SellerSections.Add(new SellerSection
                {
                    SellerId = sellerId,
                    SectionId = secId,
                    AllowedAt = DateTime.UtcNow,
                    AllowedBy = adminId
                });
            }

            await _dbContext.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RejectSellerAsync(int sellerId, string adminId)
        {
            var seller = await _sellerRepository.GetByIdAsync(sellerId);
            if (seller == null)
                return false;

            _sellerRepository.Delete(seller);
            return true;
        }

        public async Task<IEnumerable<SellerResponseDto>> GetAllSellersAsync()
        {
            return await _dbContext.Sellers
                .AsNoTracking()
                .Include(s => s.AllowedSections)
                .ThenInclude(ss => ss.Section)
                .Include(s => s.AllowedZones)
                .Select(s => new SellerResponseDto
                {
                    Id = s.Id,
                    StoreName = s.StoreName,
                    PhoneNumber = s.PhoneNumber,
                    UserId = s.UserId,
                    IsApproved = s.IsApproved,
                    ApprovedAt = s.ApprovedAt,
                    ApprovedBy = s.ApprovedBy,
                    Address = s.Address,
                    PinCode = s.PinCode,
                    City = s.City,
                    Latitude = s.Latitude,
                    Longitude = s.Longitude,
                    DeliveryRadiusKm = s.DeliveryRadiusKm,
                    RestrictToAllowedZones = s.RestrictToAllowedZones,
                    AllowedZoneIds = s.AllowedZones.Select(z => z.DeliveryPointId).ToList(),
                    AllowedSections = s.AllowedSections
                        .Where(ss => ss.Section != null)
                        .Select(ss => new SellerSectionSummaryDto
                        {
                            Id = ss.Section!.Id,
                            Name = ss.Section.Name,
                            Slug = ss.Section.Slug
                        }).ToList()
                })
                .ToListAsync();
        }
    }
}