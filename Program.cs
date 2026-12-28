using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using GroCartAPI.Database;
using GroCartAPI.Helper;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Repository;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using GroCartAPI.Extensions;
using Microsoft.OpenApi.Models;
using Newtonsoft.Json;

// 🔧 Fix Linux inotify instance limit on shared cloud containers (Render / Docker)
Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "true");
AppContext.SetSwitch("Npgsql.EnableLegacyTimestampBehavior", true);

// 🔧 Ensure System.Net.NameResolution resolves reliably across all runtimes
AppDomain.CurrentDomain.AssemblyResolve += (sender, args) =>
{
    var name = new System.Reflection.AssemblyName(args.Name).Name;
    if (string.Equals(name, "System.Net.NameResolution", StringComparison.OrdinalIgnoreCase))
    {
        var appPath = System.IO.Path.Combine(AppContext.BaseDirectory, "System.Net.NameResolution.dll");
        if (System.IO.File.Exists(appPath))
        {
            return System.Reflection.Assembly.LoadFrom(appPath);
        }
        var runtimeDir = System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory();
        var candidate = System.IO.Path.Combine(runtimeDir, "System.Net.NameResolution.dll");
        if (System.IO.File.Exists(candidate))
        {
            return System.Reflection.Assembly.LoadFrom(candidate);
        }
    }
    return null;
};

try
{
    var baseDll = System.IO.Path.Combine(AppContext.BaseDirectory, "System.Net.NameResolution.dll");
    if (System.IO.File.Exists(baseDll)) System.Reflection.Assembly.LoadFrom(baseDll);
}
catch { }

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.

builder.Services.AddControllers()
    .AddNewtonsoftJson(options =>
    {
        options.SerializerSettings.ReferenceLoopHandling = ReferenceLoopHandling.Ignore;
    });

builder.Services.AddSwaggerGen(options =>
{
    // Basic Swagger Info
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "GroCart API",
        Version = "v1",
        Description = "API for GroCart E-Commerce Application"
    });

    // 🔐 JWT Authentication Configuration
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Enter JWT token in the format: Bearer {your token}",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    // Apply JWT globally to all endpoints
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});


async Task SeedRolesAsync(IServiceProvider services)
{
    var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
    string[] roles = { "Admin", "Seller", "Rider", "Customer" };

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new IdentityRole(role));
    }
}

var rawConnCandidates = new[]
{
    builder.Configuration.GetConnectionString("DefaultConnection"),
    Environment.GetEnvironmentVariable("DATABASE_URL"),
    builder.Configuration["DATABASE_URL"],
    Environment.GetEnvironmentVariable("ConnectionStrings__DefaultConnection"),
};
var rawConn = rawConnCandidates.FirstOrDefault(c => !string.IsNullOrWhiteSpace(c));

var connectionString = ParseConnectionString(rawConn);
bool isPostgres = !string.IsNullOrEmpty(connectionString) &&
    (connectionString.Contains("Host=", StringComparison.OrdinalIgnoreCase) ||
     connectionString.Contains("Port=5432", StringComparison.OrdinalIgnoreCase) ||
     connectionString.Contains("supabase.co", StringComparison.OrdinalIgnoreCase));

if (isPostgres)
{
    Console.WriteLine("[Database] Initializing PostgreSQL provider (Supabase/Cloud)...");
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseNpgsql(connectionString, npgsqlOptions =>
        {
            npgsqlOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorCodesToAdd: null);
            npgsqlOptions.CommandTimeout(60);
        }));
}
else
{
    Console.WriteLine("[Database] Initializing SQL Server provider (Local/Azure)...");
    builder.Services.AddDbContext<ApplicationDbContext>(options =>
        options.UseSqlServer(connectionString, sqlOptions =>
        {
            sqlOptions.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null);
            sqlOptions.CommandTimeout(60);
        }));
}

builder.Services.AddIdentity<ApplicationUser, IdentityRole>()
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

builder.Services.AddMemoryCache();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<JwtTokenHelper>();
// 🆓 Free zero-cost OTP Service (No Twilio purchase required for UAT / Prod)
builder.Services.AddScoped<IOtpService, MockOtpService>();
builder.Services.AddScoped<IRefreshTokenRepository, RefreshTokenRepository>();
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IPasswordHasher<ApplicationUser>, PasswordHasher<ApplicationUser>>();

builder.Services.AddScoped<IProductRepository, ProductRepository>();
builder.Services.AddScoped<IProductService, ProductService>();

builder.Services.AddScoped<IBasketService, BasketService>();
builder.Services.AddScoped<IBasketRepository, BasketRepository>();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IBlobStorageService, BlobStorageService>();
builder.Services.AddScoped<IWishlistService, WishlistService>();
builder.Services.AddHttpClient<ISaiSupermarketCatalogService, SaiSupermarketCatalogService>();
builder.Services.AddHttpClient<IBwgCatalogService, BwgCatalogService>();
builder.Services.AddHttpClient<IOpenFoodFactsService, OpenFoodFactsService>();
builder.Services.AddHttpClient<IAiProductCatalogService, GeminiAiCatalogService>();

// 🌟 Master Barcode Lookup & Provider-Agnostic Dual-Photo Packaging AI Services
builder.Services.AddSingleton<IBarcodeValidationService, BarcodeValidationService>();
builder.Services.AddHttpClient<IVisionAiProviderClient, VisionAiProviderClient>();
builder.Services.AddHttpClient<IProductStudioImageService, FlexibleProductStudioImageService>();
builder.Services.AddHttpClient<IDualPhotoPackagingService, FlexibleDualPhotoPackagingService>();

builder.Services.AddScoped<IBrandService, BrandService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();
builder.Services.AddScoped<IExcelCatalogImportService, ExcelCatalogImportService>();
builder.Services.AddScoped<IAdminCatalogCurationService, AdminCatalogCurationService>();

builder.Services.AddScoped<IBrandRepository, BrandRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();

builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();

builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IDeliveryPointAddressService, DeliveryPointAddressService>();
builder.Services.AddScoped<IUserAddressService, UserAddressService>();
builder.Services.AddScoped<IUserAddressRepository, UserAddressRepository>();

builder.Services.AddScoped<IDeliveryService, DeliveryService>();
builder.Services.AddScoped<IWalletService, WalletService>();
builder.Services.AddScoped<IFlashSalePricingService, FlashSalePricingService>();
builder.Services.AddSingleton<IOrderRealtimeService, OrderRealtimeService>();
builder.Services.AddScoped<ISearchSynonymService, SearchSynonymService>();

builder.Services.AddScoped<ISellerRepository, SellerRepository>();
builder.Services.AddScoped<ISellerService, SellerService>();

builder.Services.AddScoped<IContentSafetyService, ContentSafetyService>();
builder.Services.AddScoped<IErrorLogService, ErrorLogService>();

builder.Services.AddScoped(typeof(IGenericRepository<>), typeof(GenericRepository<>));

builder.Services.AddJwtAuthentication(builder.Configuration);

try
{
    var firebaseKeyPath = Path.Combine(builder.Environment.ContentRootPath, "firebaseKey.json");
    if (File.Exists(firebaseKeyPath) && FirebaseApp.DefaultInstance == null)
    {
        FirebaseApp.Create(new AppOptions()
        {
            Credential = GoogleCredential.FromFile(firebaseKeyPath),
        });
    }
}
catch (Exception ex)
{
    Console.WriteLine($"Firebase initialization skipped/failed: {ex.Message}");
}

builder.Services.AddHealthChecks();

builder.Services.AddCors(options =>
{
    options.AddPolicy("DevelopmentCors", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });

    var allowedOrigins = builder.Configuration.GetSection("CorsSettings:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
    options.AddPolicy("ProductionCors", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyMethod()
                  .AllowAnyHeader()
                  .AllowCredentials();
        }
        else
        {
            policy.AllowAnyOrigin()
                  .AllowAnyMethod()
                  .AllowAnyHeader();
        }
    });
});

var app = builder.Build();

// Enable Swagger
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "GroCart API v1");
});

if (!app.Environment.IsDevelopment())
{
    app.UseHttpsRedirection();
    app.UseHsts();
}

// Select CORS policy based on environment
if (app.Environment.IsDevelopment())
{
    app.UseCors("DevelopmentCors");
}
else
{
    app.UseCors("ProductionCors");
}

var webRoot = Path.Combine(app.Environment.ContentRootPath, "wwwroot");
if (!Directory.Exists(webRoot)) Directory.CreateDirectory(webRoot);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(webRoot),
    RequestPath = ""
});

// 🔍 Transaction Tracking & Global Exception Logging Middlewares
app.UseMiddleware<CorrelationIdMiddleware>();
app.UseMiddleware<GlobalExceptionMiddleware>();

app.UseAuthentication(); // Must come before Authorization
app.UseAuthorization();

app.UseWebSockets(new WebSocketOptions
{
    KeepAliveInterval = TimeSpan.FromSeconds(40)
});

app.Map("/ws/orders", async context =>
{
    var realtime = context.RequestServices.GetRequiredService<IOrderRealtimeService>();
    await realtime.HandleWebSocketAsync(context);
});

// 💓 Health Check Endpoints for Load Balancers & Monitoring
app.MapHealthChecks("/health");

app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    try
    {
        var dbContext = services.GetRequiredService<ApplicationDbContext>();
        if (isPostgres)
        {
            Console.WriteLine("[Database] Ensuring PostgreSQL schema exists in Supabase/Cloud...");
            try
            {
                var creator = Microsoft.EntityFrameworkCore.Infrastructure.AccessorExtensions.GetService<Microsoft.EntityFrameworkCore.Storage.IRelationalDatabaseCreator>(dbContext.Database);
                await creator.CreateTablesAsync();
                Console.WriteLine("[Database] All PostgreSQL tables created successfully!");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[Database] Tables already exist or info: {ex.Message}");
            }

            await PostgresSchemaUpgrader.EnsureUpgradedAsync(dbContext);

            // 🚀 Auto-seed 1,602 catalog items if Supabase is fresh
            var seedPath = Path.Combine(app.Environment.ContentRootPath, "seed_catalog.sql");
            if (File.Exists(seedPath))
            {
                var prodCount = await dbContext.Products.CountAsync();
                if (prodCount == 0)
                {
                    Console.WriteLine("[Database] Seeding 1,602 products, categories, brands, and delivery points to Supabase...");
                    var lines = await File.ReadAllLinesAsync(seedPath);
                    int inserted = 0;
                    foreach (var line in lines)
                    {
                        var trimmed = line.Trim();
                        if (trimmed.StartsWith("INSERT INTO", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                await dbContext.Database.ExecuteSqlRawAsync(trimmed);
                                inserted++;
                            }
                            catch (Exception insertEx)
                            {
                                Console.WriteLine($"[Seed Notice] Skipping statement: {insertEx.Message}");
                            }
                        }
                    }
                    Console.WriteLine($"[Database] {inserted} catalog items seeded to Supabase successfully!");
                    foreach (var tbl in new[] { "DeliveryPointAddresses", "Categories", "Brands", "Products" })
                    {
                        try
                        {
                            await dbContext.Database.ExecuteSqlRawAsync(
                                $"SELECT setval(pg_get_serial_sequence('\"{tbl}\"', 'Id'), COALESCE((SELECT MAX(\"Id\") FROM \"{tbl}\"), 1), true);");
                        }
                        catch { }
                    }
                }
            }
        }
        else
        {
            await dbContext.Database.MigrateAsync();
        }

        await SeedRolesAsync(services);

        // Ensure all approved Seller accounts also carry the Identity "Seller" role (needed for JWT Role claims)
        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        var approvedSellerUserIds = await dbContext.Sellers
            .Where(s => s.IsApproved && !string.IsNullOrEmpty(s.UserId))
            .Select(s => s.UserId)
            .Distinct()
            .ToListAsync();
        foreach (var sellerUserId in approvedSellerUserIds)
        {
            var sellerUser = await userManager.FindByIdAsync(sellerUserId);
            if (sellerUser != null && !await userManager.IsInRoleAsync(sellerUser, "Seller"))
            {
                await userManager.AddToRoleAsync(sellerUser, "Seller");
            }
        }

        // 🌟 Seed Top-Level Sections (Grocery, Stationery, Sports, Electronics, Pharmacy) & link existing Categories/Sellers
        if (!await dbContext.Sections.AnyAsync())
        {
            dbContext.Sections.AddRange(
                new Section { Name = "Grocery", Slug = "grocery", Description = "Daily essentials, fresh food, staples, snacks & personal care", IconName = "basket-outline", DisplayOrder = 1, IsActive = true },
                new Section { Name = "Stationery", Slug = "stationery", Description = "Notebooks, pens, office supplies, art & school items", IconName = "pencil-outline", DisplayOrder = 2, IsActive = true },
                new Section { Name = "Sports", Slug = "sports", Description = "Cricket, fitness gear, sportswear & outdoor equipment", IconName = "football-outline", DisplayOrder = 3, IsActive = true },
                new Section { Name = "Electronics", Slug = "electronics", Description = "Chargers, cables, earphones & everyday accessories", IconName = "hardware-chip-outline", DisplayOrder = 4, IsActive = true },
                new Section { Name = "Pharmacy", Slug = "pharmacy", Description = "Wellness, first aid & health supplements", IconName = "medkit-outline", DisplayOrder = 5, IsActive = true }
            );
            await dbContext.SaveChangesAsync();
            Console.WriteLine("[Database] Seeded default Sections (Grocery, Stationery, Sports, Electronics, Pharmacy).");
        }

        // Backfill Categories without a SectionId -> match keyword or default to Grocery
        var allSectionsList = await dbContext.Sections.AsNoTracking().ToListAsync();
        var sectionBySlug = allSectionsList.ToDictionary(s => s.Slug, StringComparer.OrdinalIgnoreCase);
        var unsectionedCategories = await dbContext.Categories.Where(c => c.SectionId == null).ToListAsync();
        if (unsectionedCategories.Count > 0 && sectionBySlug.TryGetValue("grocery", out var grocerySec))
        {
            foreach (var cat in unsectionedCategories)
            {
                string slug = CatalogNormalizationHelper.InferSectionSlugFromCategory(cat.Name);
                cat.SectionId = sectionBySlug.TryGetValue(slug, out var matched) ? matched.Id : grocerySec.Id;
            }
            await dbContext.SaveChangesAsync();
        }

        // Ensure existing Sellers who pre-date SellerSections default to Grocery only (cannot sell Stationery/Sports unless Admin allows)
        if (sectionBySlug.TryGetValue("grocery", out var defaultGrocerySec))
        {
            var sellersWithoutSections = await dbContext.Sellers
                .Where(s => !dbContext.SellerSections.Any(ss => ss.SellerId == s.Id))
                .ToListAsync();
            if (sellersWithoutSections.Count > 0)
            {
                foreach (var s in sellersWithoutSections)
                {
                    dbContext.SellerSections.Add(new SellerSection
                    {
                        SellerId = s.Id,
                        SectionId = defaultGrocerySec.Id,
                        AllowedAt = DateTime.UtcNow,
                        AllowedBy = "MigrationDefaultGrocery"
                    });
                }
                await dbContext.SaveChangesAsync();
            }
        }

        // Seed default configurable coordinates / PINs for existing DeliveryPoints & Sellers if null
        var unlocatedPoints = await dbContext.DeliveryPointAddresses
            .Where(dp => dp.Latitude == null || dp.Longitude == null)
            .OrderBy(dp => dp.Id)
            .ToListAsync();
        if (unlocatedPoints.Count > 0)
        {
            double baseLat = 15.1745;
            double baseLng = 76.6490;
            for (int i = 0; i < unlocatedPoints.Count; i++)
            {
                var pt = unlocatedPoints[i];
                // Spread localities realistically (~0.4 km to ~3.6 km from hub)
                pt.Latitude ??= Math.Round(baseLat + (i * 0.0052), 6);
                pt.Longitude ??= Math.Round(baseLng + ((i % 2 == 0 ? 1 : -1) * i * 0.0035), 6);
                pt.PinCode ??= "583275";
                pt.City ??= "Township Hub";
            }
            await dbContext.SaveChangesAsync();
        }

        var unlocatedSellers = await dbContext.Sellers
            .Where(s => s.Latitude == null || s.Longitude == null)
            .ToListAsync();
        if (unlocatedSellers.Count > 0)
        {
            foreach (var s in unlocatedSellers)
            {
                s.Latitude ??= 15.1745;
                s.Longitude ??= 76.6490;
                s.PinCode ??= "583275";
                s.City ??= "Township Hub";
            }
            await dbContext.SaveChangesAsync();
        }

        // Backfill pre-migration DeliveryFeeConfigs & DeliveryPointAddresses defaults once
        var legacyFeeConfigs = await dbContext.DeliveryFeeConfigs
            .Where(c => c.RoadWindingFactor == 0)
            .ToListAsync();
        if (legacyFeeConfigs.Count > 0)
        {
            foreach (var c in legacyFeeConfigs)
            {
                c.BaseDistanceKm = 2.00m;
                c.PerKmFeeAfterBase = 6.00m;
                c.MaxDeliveryRadiusKm = 5.00m;
                c.RoadWindingFactor = 1.25m;
                c.MinRiderPayout = 25.00m;
                c.FreeOverBaseDistanceOnly = true;
                c.ChargeRoundUpPerKm = true;
            }
            await dbContext.SaveChangesAsync();
        }

        if (await dbContext.DeliveryPointAddresses.AnyAsync() && !await dbContext.DeliveryPointAddresses.AnyAsync(dp => dp.IsActive))
        {
            var allPointsToActivate = await dbContext.DeliveryPointAddresses.ToListAsync();
            foreach (var pt in allPointsToActivate)
                pt.IsActive = true;
            await dbContext.SaveChangesAsync();
        }

        // 🌟 Auto-sync Option A: Populate MasterProducts from existing verified items if empty
        if (!await dbContext.MasterProducts.AnyAsync())
        {
            var verifiedProducts = await dbContext.Products
                .Where(p => p.IsMasterProduct || (p.Barcode != null && p.Barcode != ""))
                .ToListAsync();

            foreach (var p in verifiedProducts)
            {
                var master = new MasterProduct
                {
                    Name = p.Name,
                    Barcode = p.Barcode,
                    ImageUrl = p.ImageUrl,
                    CategoryId = p.CategoryId,
                    BrandId = p.BrandId,
                    SuggestedMrp = p.SuggestedMrp ?? p.Price,
                    UnitSize = p.UnitSize ?? "1 Unit",
                    Description = p.Description,
                    IsApprovedByAdmin = true,
                    CreatedAt = DateTime.UtcNow
                };
                dbContext.MasterProducts.Add(master);
                await dbContext.SaveChangesAsync();

                p.MasterProductId = master.Id;
            }
            await dbContext.SaveChangesAsync();
            Console.WriteLine($"[Database] Seeded {verifiedProducts.Count} verified products into MasterProducts table!");
        }

        Console.WriteLine("[Database] Schema ready and roles seeded successfully!");
    }
    catch (Exception ex)
    {
        Console.WriteLine($"Database initialization warning: {ex.Message}");
    }
}

// 🌐 Dynamic Port Handling (Honors launchSettings locally, uses PORT on Cloud/Docker)
var port = Environment.GetEnvironmentVariable("PORT") ?? Environment.GetEnvironmentVariable("ASPNETCORE_HTTP_PORTS");
if (!string.IsNullOrEmpty(port))
{
    app.Run($"http://0.0.0.0:{port}");
}
else
{
    app.Run(); // Respects launchSettings.json (http://0.0.0.0:5000 / https://0.0.0.0:7287)
}

static string? ParseConnectionString(string? rawConn)
{
    if (string.IsNullOrWhiteSpace(rawConn)) return rawConn;

    var cleaned = rawConn.Trim().Trim('"', '\'');
    foreach (var prefix in new[] { "DATABASE_URL=", "DefaultConnection=", "ConnectionStrings__DefaultConnection=" })
    {
        if (cleaned.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned.Substring(prefix.Length).Trim().Trim('"', '\'');
        }
    }

    if (cleaned.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        cleaned.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        try
        {
            var cleanUriStr = cleaned.Replace("[", "").Replace("]", "");
            var uri = new Uri(cleanUriStr);
            var userInfo = uri.UserInfo.Split(':', 2);
            var username = Uri.UnescapeDataString(userInfo[0]);
            var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
            var p = uri.Port > 0 ? uri.Port : 5432;
            var database = uri.AbsolutePath.TrimStart('/');
            if (string.IsNullOrEmpty(database)) database = "postgres";

            return $"Host={uri.Host};Port={p};Database={database};Username={username};Password={password};SSL Mode=Require;Trust Server Certificate=true;";
        }
        catch
        {
            return cleaned;
        }
    }

    return cleaned;
}
