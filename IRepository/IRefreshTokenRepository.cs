using GroCartAPI.Database;

namespace GroCartAPI.IRepository
{
    public interface IRefreshTokenRepository
    {
        Task AddRefreshTokenAsync(RefreshToken token);
        Task<RefreshToken?> GetRefreshTokenAsync(string token);
        Task RevokeRefreshTokenAsync(string token, string replacedByToken = null);
        Task SaveChangesAsync();
    }
}
