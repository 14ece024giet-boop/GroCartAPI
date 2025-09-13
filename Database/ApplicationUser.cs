using Microsoft.AspNetCore.Identity;

namespace GroCartAPI.Database
{
    public class ApplicationUser : IdentityUser
    {
        public string Name { get; set; }
        public bool IsPhoneVerified { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public ICollection<RefreshToken> RefreshTokens { get; set; }
    }
}