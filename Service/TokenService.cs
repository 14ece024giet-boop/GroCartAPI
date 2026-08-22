using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

public class TokenService : ITokenService
{
    private readonly IConfiguration _config;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ApplicationDbContext _context;

    public TokenService(IConfiguration config,
                        UserManager<ApplicationUser> userManager,
                        ApplicationDbContext context)
    {
        _config = config;
        _userManager = userManager;
        _context = context;
    }

    public async Task<string> GenerateAccessToken(ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);

        var claims = new List<Claim>
        {
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.UserName ?? ""),
            new Claim("phone_number", user.PhoneNumber ?? "")
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(_config["JwtSettings:SecretKey"] ?? _config["Jwt:SecretKey"] ?? throw new ArgumentNullException("JwtSettings:SecretKey"))
        );

        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _config["JwtSettings:Issuer"] ?? _config["Jwt:Issuer"],
            audience: _config["JwtSettings:Audience"] ?? _config["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddHours(2),
            signingCredentials: creds
        );

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public RefreshToken GenerateRefreshToken(string ipAddress)
    {
        return new RefreshToken
        {
            Token = Guid.NewGuid().ToString(),
            Expires = DateTime.UtcNow.AddDays(7),
            Created = DateTime.UtcNow,
            CreatedByIp = ipAddress
        };
    }

    public async Task SaveRefreshTokenAsync(RefreshToken token)
    {
        _context.RefreshTokens.Add(token);
        await _context.SaveChangesAsync();
    }

    public async Task RevokeRefreshTokenAsync(string token)
    {
        var existing = _context.RefreshTokens.FirstOrDefault(x => x.Token == token);

        if (existing != null)
        {
            existing.Revoked = DateTime.UtcNow;
            await _context.SaveChangesAsync();
        }
    }

    public async Task RemoveUserRefreshTokensAsync(string userId)
    {
        var tokens = _context.RefreshTokens
            .Where(t => t.UserId == userId && t.Revoked == null);

        foreach (var token in tokens)
        {
            token.Revoked = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
    }
}