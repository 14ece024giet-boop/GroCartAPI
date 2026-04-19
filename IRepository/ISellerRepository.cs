using GroCartAPI.Models.ProCatBranOrdAddPay;

namespace GroCartAPI.IRepository
{
    public interface ISellerRepository
    {
        Task<Seller?> GetByUserIdAsync(string userId);
        Task<bool> SellerExistsAsync(string userId);
        Task AddAsync(Seller seller);

        Task SaveChangesAsync();
    }
}