using FirebaseAdmin;
using Google.Apis.Auth.OAuth2;
using GroCartAPI.Database;
using GroCartAPI.Helper;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Repository;
using GroCartAPI.Service;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using GroCartAPI.Extensions;
using Microsoft.OpenApi.Models;
using Newtonsoft.Json;

// 🔧 Fix Linux inotify instance limit on shared cloud containers (Render / Docker)
Environment.SetEnvironmentVariable("DOTNET_USE_POLLING_FILE_WATCHER", "true");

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
    string[] roles = { "Admin", "Seller", "Customer" };

    foreach (var role in roles)
    {
        if (!await roleManager.RoleExistsAsync(role))
            await roleManager.CreateAsync(new IdentityRole(role));
    }
}

var rawConn = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? Environment.GetEnvironmentVariable("DATABASE_URL")
    ?? builder.Configuration["DATABASE_URL"];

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

builder.Services.AddScoped<IBrandService, BrandService>();
builder.Services.AddScoped<ICategoryService, CategoryService>();

builder.Services.AddScoped<IBrandRepository, BrandRepository>();
builder.Services.AddScoped<ICategoryRepository, CategoryRepository>();

builder.Services.AddScoped<IOrderRepository, OrderRepository>();
builder.Services.AddScoped<IOrderService, OrderService>();

builder.Services.AddScoped<ICheckoutService, CheckoutService>();
builder.Services.AddScoped<IDeliveryPointAddressService, DeliveryPointAddressService>();
builder.Services.AddScoped<IUserAddressService, UserAddressService>();
builder.Services.AddScoped<IUserAddressRepository, UserAddressRepository>();

builder.Services.AddScoped<IDeliveryService, DeliveryService>();
builder.Services.AddScoped<ISearchSynonymService, SearchSynonymService>();

builder.Services.AddScoped<ISellerRepository, SellerRepository>();
builder.Services.AddScoped<ISellerService, SellerService>();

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
if (app.Environment.IsDevelopment() || app.Environment.IsEnvironment("UAT") || string.IsNullOrEmpty(Environment.GetEnvironmentVariable("PORT")))
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "GroCart API v1");
    });
}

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
                }
            }
        }
        else
        {
            await dbContext.Database.MigrateAsync();
        }
        await SeedRolesAsync(services);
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

    if (rawConn.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) ||
        rawConn.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
    {
        try
        {
            var cleanUriStr = rawConn.Replace("[", "").Replace("]", "");
            var uri = new Uri(cleanUriStr);
            var userInfo = uri.UserInfo.Split(':');
            var username = userInfo[0];
            var password = userInfo.Length > 1 ? userInfo[1] : "";
            var p = uri.Port > 0 ? uri.Port : 5432;
            var database = uri.AbsolutePath.TrimStart('/');
            if (string.IsNullOrEmpty(database)) database = "postgres";

            return $"Host={uri.Host};Port={p};Database={database};Username={username};Password={password};SSL Mode=Require;Trust Server Certificate=true;";
        }
        catch
        {
            return rawConn;
        }
    }

    return rawConn;
}
