using GroCartAPI.Database;
using GroCartAPI.Models;

namespace GroCartAPI.IService
{
    public interface ITokenService
    {
        // 🔹 Generate JWT Access Token (with roles)
        Task<string> GenerateAccessToken(ApplicationUser user);

        // 🔹 Generate Refresh Token
        RefreshToken GenerateRefreshToken(string ipAddress);

        // 🔹 Save Refresh Token to DB
        Task SaveRefreshTokenAsync(RefreshToken refreshToken);

        // 🔹 Revoke Refresh Token (Logout)
        Task RevokeRefreshTokenAsync(string token);

        Task RemoveUserRefreshTokensAsync(string userId);

    }
}