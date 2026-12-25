using GroCartAPI.Models;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Database
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        // DbSets
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<Product> Products { get; set; }
        public DbSet<Section> Sections { get; set; }
        public DbSet<SellerSection> SellerSections { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Brand> Brands { get; set; }
        public DbSet<Basket> Baskets { get; set; }
        public DbSet<BasketItem> BasketItems { get; set; }
        public DbSet<Order> Orders { get; set; }
        public DbSet<OrderItem> OrderItems { get; set; }
        public DbSet<Coupon> Coupons { get; set; }
        public DbSet<UserAddress> UserAddresses { get; set; }
        public DbSet<DeliveryPointAddress> DeliveryPointAddresses { get; set; }
        public DbSet<Seller> Sellers { get; set; }
        public DbSet<SellerDeliveryZone> SellerDeliveryZones { get; set; }
        public DbSet<Wallet> Wallets { get; set; }
        public DbSet<WalletTransaction> WalletTransactions { get; set; }
        public DbSet<ApiErrorLog> ApiErrorLogs { get; set; }
        public DbSet<Banner> Banners { get; set; }
        public DbSet<FlashSale> FlashSales { get; set; }
        public DbSet<FlashSaleProduct> FlashSaleProducts { get; set; }
        public DbSet<Wishlist> Wishlists { get; set; }
        public DbSet<ProductVariant> ProductVariants { get; set; }
        public DbSet<DeliveryFeeConfig> DeliveryFeeConfigs { get; set; }
        public DbSet<SearchSynonym> SearchSynonyms { get; set; }
        public DbSet<MasterProduct> MasterProducts { get; set; }
        public DbSet<StagedProduct> StagedProducts { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            // ===============================
            // ApiErrorLog Indexes
            // ===============================
            builder.Entity<ApiErrorLog>(entity =>
            {
                entity.HasKey(e => e.Id);
                entity.HasIndex(e => e.CorrelationId);
                entity.HasIndex(e => e.Timestamp);
                entity.HasIndex(e => e.StatusCode);
                entity.HasIndex(e => e.RequestPath);
            });

            // ===============================
            // RefreshToken → ApplicationUser
            // ===============================
            builder.Entity<RefreshToken>()
                .HasKey(rt => rt.Id);

            builder.Entity<RefreshToken>()
                .HasOne(rt => rt.User)
                .WithMany(u => u.RefreshTokens)
                .HasForeignKey(rt => rt.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            // ===============================
            // Product Relationships
            // ===============================
            builder.Entity<Product>()
                .HasOne(p => p.Category)
                .WithMany(c => c.Products)
                .HasForeignKey(p => p.CategoryId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<Product>()
                .HasOne(p => p.Brand)
                .WithMany(b => b.Products)
                .HasForeignKey(p => p.BrandId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<Product>()
                .HasOne(p => p.Seller)
                .WithMany(s => s.Products)
                .HasForeignKey(p => p.SellerId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===============================
            // ProductVariant Relationship
            // ===============================
            builder.Entity<ProductVariant>()
                .HasOne(pv => pv.Product)
                .WithMany(p => p.Variants)
                .HasForeignKey(pv => pv.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // ===============================
            // FlashSaleProduct Relationships
            // ===============================
            builder.Entity<FlashSaleProduct>()
                .HasOne(fsp => fsp.FlashSale)
                .WithMany(fs => fs.FlashSaleProducts)
                .HasForeignKey(fsp => fsp.FlashSaleId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<FlashSaleProduct>()
                .HasOne(fsp => fsp.Product)
                .WithMany()
                .HasForeignKey(fsp => fsp.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            // ===============================
            // Basket Relationships
            // ===============================
            builder.Entity<Basket>()
                .HasOne(b => b.User)
                .WithMany(u => u.Baskets)
                .HasForeignKey(b => b.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Entity<BasketItem>()
                .HasOne(bi => bi.Basket)
                .WithMany(b => b.BasketItems)
                .HasForeignKey(bi => bi.BasketId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<BasketItem>()
                .HasOne(bi => bi.Product)
                .WithMany()
                .HasForeignKey(bi => bi.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===============================
            // Order Relationships
            // ===============================
            builder.Entity<Order>()
                .Property(o => o.UserId)
                .HasMaxLength(450)
                .IsRequired();

            builder.Entity<Order>()
                .HasOne(o => o.User)
                .WithMany(u => u.Orders)
                .HasForeignKey(o => o.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Entity<Order>()
                .HasOne(o => o.UserAddress)
                .WithMany(ua => ua.Orders)
                .HasForeignKey(o => o.UserAddressId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Entity<Order>()
                .HasOne(o => o.Seller)
                .WithMany()
                .HasForeignKey(o => o.SellerId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Entity<Order>()
                .HasIndex(o => o.CheckoutBatchId);

            builder.Entity<Order>()
                .HasIndex(o => o.RiderId);

            builder.Entity<Order>()
                .HasIndex(o => o.Status);

            // ===============================
            // OrderItem Relationships
            // ===============================
            builder.Entity<OrderItem>()
                .HasOne(oi => oi.Order)
                .WithMany(o => o.OrderItems)
                .HasForeignKey(oi => oi.OrderId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<OrderItem>()
                .HasOne(oi => oi.Product)
                .WithMany()
                .HasForeignKey(oi => oi.ProductId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===============================
            // UserAddress Relationships
            // ===============================
            builder.Entity<UserAddress>()
                .HasOne(ua => ua.User)
                .WithMany(u => u.UserAddresses)
                .HasForeignKey(ua => ua.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Entity<UserAddress>()
                .HasOne(ua => ua.DeliveryPointAddress)
                .WithMany(dp => dp.UserAddresses)
                .HasForeignKey(ua => ua.DeliveryPointId)
                .OnDelete(DeleteBehavior.Restrict);

            // ===============================
            // Section & SellerAllowedSections
            // ===============================
            builder.Entity<Section>(entity =>
            {
                entity.HasKey(s => s.Id);
                entity.HasIndex(s => s.Slug).IsUnique();
                entity.HasIndex(s => s.Name);
            });

            builder.Entity<Category>()
                .HasOne(c => c.Section)
                .WithMany(s => s.Categories)
                .HasForeignKey(c => c.SectionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<SellerSection>(entity =>
            {
                entity.HasKey(ss => ss.Id);
                entity.HasIndex(ss => new { ss.SellerId, ss.SectionId }).IsUnique();

                entity.HasOne(ss => ss.Seller)
                    .WithMany(s => s.AllowedSections)
                    .HasForeignKey(ss => ss.SellerId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(ss => ss.Section)
                    .WithMany(sec => sec.SellerSections)
                    .HasForeignKey(ss => ss.SectionId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // ===============================
            // Seller Unique Constraint
            // ===============================
            builder.Entity<Seller>()
                .HasIndex(s => s.UserId)
                .IsUnique();

            // ===============================
            // Wishlist Relationships
            // ===============================
            builder.Entity<Wishlist>()
                .HasOne(w => w.User)
                .WithMany()
                .HasForeignKey(w => w.UserId)
                .OnDelete(DeleteBehavior.NoAction);

            builder.Entity<Wishlist>()
                .HasOne(w => w.Product)
                .WithMany()
                .HasForeignKey(w => w.ProductId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Entity<Wishlist>()
                .HasIndex(w => new { w.UserId, w.ProductId })
                .IsUnique();

            // ===============================
            // Decimal Precision
            // ===============================
            builder.Entity<Order>()
                .Property(o => o.Subtotal)
                .HasColumnType("decimal(18,2)");

            builder.Entity<Order>()
                .Property(o => o.Discount)
                .HasColumnType("decimal(18,2)");

            builder.Entity<Order>()
                .Property(o => o.DeliveryFee)
                .HasColumnType("decimal(18,2)");

            builder.Entity<Order>()
                .Property(o => o.TotalAmount)
                .HasColumnType("decimal(18,2)");

            builder.Entity<OrderItem>()
                .Property(oi => oi.UnitPrice)
                .HasColumnType("decimal(18,2)");

            builder.Entity<Product>()
                .Property(p => p.Price)
                .HasColumnType("decimal(18,2)");

            // ===============================
            // MasterProduct (Option A) Indexes & Relationships
            // ===============================
            builder.Entity<MasterProduct>(entity =>
            {
                entity.HasKey(m => m.Id);
                entity.HasIndex(m => m.Barcode);
                entity.HasIndex(m => m.Name);

                entity.HasOne(m => m.Category)
                    .WithMany()
                    .HasForeignKey(m => m.CategoryId)
                    .OnDelete(DeleteBehavior.Restrict);

                entity.HasOne(m => m.Brand)
                    .WithMany()
                    .HasForeignKey(m => m.BrandId)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Product (Seller Store Inventory) -> MasterProduct Relationship
            builder.Entity<Product>()
                .HasOne(p => p.MasterProduct)
                .WithMany(m => m.SellerProducts)
                .HasForeignKey(p => p.MasterProductId)
                .OnDelete(DeleteBehavior.SetNull);

            builder.Entity<SellerDeliveryZone>(entity =>
            {
                entity.HasKey(z => z.Id);
                entity.HasIndex(z => new { z.SellerId, z.DeliveryPointId }).IsUnique();

                entity.HasOne(z => z.Seller)
                    .WithMany(s => s.AllowedZones)
                    .HasForeignKey(z => z.SellerId)
                    .OnDelete(DeleteBehavior.Cascade);

                entity.HasOne(z => z.DeliveryPointAddress)
                    .WithMany(d => d.SellerZones)
                    .HasForeignKey(z => z.DeliveryPointId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Wallet>(entity =>
            {
                entity.HasKey(w => w.Id);
                entity.HasIndex(w => w.UserId).IsUnique();
                entity.HasOne(w => w.User)
                    .WithMany()
                    .HasForeignKey(w => w.UserId)
                    .OnDelete(DeleteBehavior.NoAction);
            });

            builder.Entity<WalletTransaction>(entity =>
            {
                entity.HasKey(t => t.Id);
                entity.HasIndex(t => t.OrderId);
                entity.HasIndex(t => t.CreatedAt);
                entity.HasOne(t => t.Wallet)
                    .WithMany(w => w.Transactions)
                    .HasForeignKey(t => t.WalletId)
                    .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}