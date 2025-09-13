using GroCartAPI.Database;
using GroCartAPI.IRepository;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Repository
{
    public class RefreshTokenRepository : IRefreshTokenRepository
    {
        private readonly ApplicationDbContext _context;

        public RefreshTokenRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task AddRefreshTokenAsync(RefreshToken token)
        {
            await _context.RefreshTokens.AddAsync(token);
        }
        public async Task<RefreshToken?> GetRefreshTokenAsync(string token)
        {
            return await _context.RefreshTokens
                .Include(rt => rt.User)
                .FirstOrDefaultAsync(rt => rt.Token == token);
        }

        public async Task RevokeRefreshTokenAsync(string token, string replacedByToken = null)
        {
            var refreshToken = await GetRefreshTokenAsync(token);

            if (refreshToken == null)
                throw new ArgumentException("Refresh token not found");

            refreshToken.Revoked = DateTime.UtcNow;
            refreshToken.ReplacedByToken = replacedByToken;

            _context.RefreshTokens.Update(refreshToken);
        }
        public async Task SaveChangesAsync()
        {
            await _context.SaveChangesAsync();
        }



    }
}
