using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Identity;

namespace GroCartAPI.Database
{
    public class ApplicationUser : IdentityUser
    {
        public string Name { get; set; }
        public bool IsPhoneVerified { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
        public ICollection<UserAddress> UserAddresses { get; set; } = new List<UserAddress>();
        public ICollection<Order> Orders { get; set; } = new List<Order>();
        public ICollection<Basket> Baskets { get; set; } = new List<Basket>();


    }
}