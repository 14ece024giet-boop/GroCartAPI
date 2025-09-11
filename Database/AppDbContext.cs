using GroCartAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Database
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }
    }
}
