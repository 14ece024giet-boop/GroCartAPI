using GroCartAPI.Database;

namespace GroCartAPI.IService
{
    public interface ITokenService
    {
        string GenerateAccessToken(ApplicationUser user);
        RefreshToken GenerateRefreshToken(string ipAddress);
        Task SaveRefreshTokenAsync(RefreshToken refreshToken);
        Task<RefreshToken> GetRefreshTokenAsync(string token);
        Task RevokeRefreshTokenAsync(string token, string? replacedByToken = null);

        Task LogoutAsync(string refreshToken);
    }
}
