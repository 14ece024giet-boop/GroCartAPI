using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller;
using SellerSignUpRequest = GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Selller.SellerSignUpRequest;

namespace GroCartAPI.IService
{
    public interface ISellerService
    {
        Task<string> RegisterSellerAsync(SellerSignUpRequest request);

        Task<Seller> VerifySellerOtpAsync(string phoneNumber,string otp,SellerOtpVerificationRequest request);
        Task<IEnumerable<SellerResponseDto>> GetPendingSellersAsync();
        Task<IEnumerable<SellerResponseDto>> GetAllSellersAsync();
        Task<bool> ApproveSellerAsync(Guid sellerId, string adminId, List<int>? allowedSectionIds = null);
        Task<bool> SetSellerAllowedSectionsAsync(Guid sellerId, List<int> sectionIds, string adminId);
        Task<bool> RejectSellerAsync(int sellerId, string adminId);
    }
}