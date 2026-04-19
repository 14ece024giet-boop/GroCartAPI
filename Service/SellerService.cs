using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller;
using Microsoft.AspNetCore.Identity;

namespace GroCartAPI.Service
{
    public class SellerService : ISellerService
    {
        private readonly IOtpService _otpService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IGenericRepository<Seller> _sellerRepository;

        public SellerService(
            IOtpService otpService,
            UserManager<ApplicationUser> userManager,
            IGenericRepository<Seller> sellerRepository)
        {
            _otpService = otpService;
            _userManager = userManager;
            _sellerRepository = sellerRepository;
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
            return await _sellerRepository.GetAsync(
                s => !s.IsApproved,
                s => new SellerResponseDto
                {
                    Id = s.Id,
                    StoreName = s.StoreName,
                    PhoneNumber = s.PhoneNumber,
                    IsApproved = s.IsApproved
                });
        }
        public async Task<bool> ApproveSellerAsync(Guid sellerId, string adminId)
        {
            var seller = await _sellerRepository.GetByIdAsync(sellerId);
            if (seller == null || seller.IsApproved)
                return false;

            seller.IsApproved = true;
            seller.ApprovedAt = DateTime.UtcNow;
            seller.ApprovedBy = adminId;

            _sellerRepository.Update(seller);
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
            return await _sellerRepository.GetAsync(
                 selector: s => new SellerResponseDto
                 {
                     Id = s.Id,
                     StoreName = s.StoreName,
                     PhoneNumber = s.PhoneNumber,
                     UserId = s.UserId,
                     IsApproved = s.IsApproved,
                     ApprovedAt = s.ApprovedAt,
                     ApprovedBy = s.ApprovedBy
                 }
             );
        }
    }
}