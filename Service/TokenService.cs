using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;

namespace GroCartAPI.Service
{
    public class TokenService : ITokenService
    {
        private readonly IConfiguration _configuration;
        private readonly IRefreshTokenRepository _refreshTokenRepository;
        public TokenService(IConfiguration configuration, IRefreshTokenRepository refreshTokenRepository)
        {
            _configuration = configuration;
            _refreshTokenRepository = refreshTokenRepository;
        }

        public string GenerateAccessToken(ApplicationUser user)
        {
            var jwtSettings = _configuration.GetSection("JwtSettings");
            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings["SecretKey"]));

            var claims = new[]
            {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new Claim(ClaimTypes.Name, user.UserName ?? ""),
            // add more claims as needed
        };

            var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

            var token = new JwtSecurityToken(
                issuer: jwtSettings["Issuer"],
                audience: jwtSettings["Audience"],
                claims: claims,
                expires: DateTime.UtcNow.AddMinutes(Convert.ToDouble(jwtSettings["AccessTokenExpirationMinutes"])),
                signingCredentials: creds);

            return new JwtSecurityTokenHandler().WriteToken(token);
        }

        public RefreshToken GenerateRefreshToken(string ipAddress)
        {
            var refreshToken = new RefreshToken
            {
                Token = GenerateRandomTokenString(),
                Expires = DateTime.UtcNow.AddDays(7), // Example: valid for 7 days
                Created = DateTime.UtcNow,
                ReplacedByToken = ""
                // You can optionally store the IP address or device info here
            };

            return refreshToken;
        }

        private string GenerateRandomTokenString()
        {
            var randomNumber = new byte[64];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(randomNumber);
            return Convert.ToBase64String(randomNumber);
        }

        public async Task SaveRefreshTokenAsync(RefreshToken refreshToken)
        {
            try
            {
                await _refreshTokenRepository.AddRefreshTokenAsync(refreshToken);
            await _refreshTokenRepository.SaveChangesAsync();
            }
            catch(Exception ex)
            {
                Console.WriteLine(ex.Message);
            }
        }

        public async Task<RefreshToken> GetRefreshTokenAsync(string token)
        {
            return await _refreshTokenRepository.GetRefreshTokenAsync(token);
        }

        public async Task RevokeRefreshTokenAsync(string token, string? replacedByToken = null)
        {
            await _refreshTokenRepository.RevokeRefreshTokenAsync(token, replacedByToken);
            await _refreshTokenRepository.SaveChangesAsync();
        }

        public async Task LogoutAsync(string refreshToken)
        {
            // Call your token service to revoke the refresh token
            await _refreshTokenRepository.RevokeRefreshTokenAsync(refreshToken);

            // Optionally, clear any user sessions or cached data if applicable
        }
    }
}
