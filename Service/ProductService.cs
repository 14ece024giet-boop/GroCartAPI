using System.Linq.Expressions;
using GroCartAPI.Database;
using GroCartAPI.IRepository;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public class ProductService : IProductService
    {
        private readonly IGenericRepository<Product> _productRepository;
        private readonly IGenericRepository<Seller> _sellerRepository;
        private readonly ApplicationDbContext _dbContext;
        private readonly ISearchSynonymService _synonymService;
        private readonly IHttpContextAccessor _httpContextAccessor;

        public ProductService(
            IGenericRepository<Product> productRepository,
            IGenericRepository<Seller> sellerRepository,
            ApplicationDbContext dbContext,
            ISearchSynonymService synonymService,
            IHttpContextAccessor httpContextAccessor)
        {
            _productRepository = productRepository;
            _sellerRepository = sellerRepository;
            _dbContext = dbContext;
            _synonymService = synonymService;
            _httpContextAccessor = httpContextAccessor;
        }

        private string? ResolveImageUrl(string? rawUrl)
        {
            if (string.IsNullOrWhiteSpace(rawUrl)) return rawUrl;

            // If it's already an external CDN (Cloudinary, Unsplash), return as is
            if (rawUrl.Contains("cloudinary.com", StringComparison.OrdinalIgnoreCase) ||
                rawUrl.Contains("unsplash.com", StringComparison.OrdinalIgnoreCase))
            {
                return rawUrl;
            }

            var request = _httpContextAccessor?.HttpContext?.Request;
            var baseUrl = "https://grocart-api-uat.onrender.com";
            if (request != null && request.Host.HasValue)
            {
                var scheme = "https";
                if (request.Headers.TryGetValue("X-Forwarded-Proto", out var proto) && !string.IsNullOrEmpty(proto))
                {
                    scheme = proto.ToString();
                }
                else if (request.Host.Value.Contains("localhost", StringComparison.OrdinalIgnoreCase) ||
                         request.Host.Value.StartsWith("10.") ||
                         request.Host.Value.StartsWith("192.168."))
                {
                    scheme = string.IsNullOrEmpty(request.Scheme) ? "http" : request.Scheme;
                }
                baseUrl = $"{scheme}://{request.Host.Value}";
            }

            // Extract relative /uploads/... path
            var uploadsIndex = rawUrl.IndexOf("/uploads/", StringComparison.OrdinalIgnoreCase);
            if (uploadsIndex >= 0)
            {
                var relativePath = rawUrl.Substring(uploadsIndex);
                return $"{baseUrl}{relativePath}";
            }

            return rawUrl;
        }

        public async Task<List<Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto>> GetProductsAsync(ProductQuery query)
        {
            int takeLimit = query.Take > 0 ? query.Take : 50;

            IQueryable<Product> dbQuery = _dbContext.Products
                .AsNoTracking()
                .Include(p => p.Brand)
                .Include(p => p.Category);

            if (query.IsBestSelling.HasValue)
            {
                dbQuery = dbQuery.Where(p => p.IsBestSelling == query.IsBestSelling.Value);
            }

            if (query.IsExclusive.HasValue)
            {
                dbQuery = dbQuery.Where(p => p.IsExclusive == query.IsExclusive.Value);
            }

            if (query.CategoryId.HasValue)
            {
                dbQuery = dbQuery.Where(p => p.CategoryId == query.CategoryId.Value);
            }

            if (query.Ids != null && query.Ids.Count > 0)
            {
                dbQuery = dbQuery.Where(p => query.Ids.Contains(p.Id));
            }

            if (!string.IsNullOrWhiteSpace(query.SearchTerm))
            {
                var expandedTerms = await _synonymService.ExpandSearchTermsAsync(query.SearchTerm);
                if (expandedTerms.Count > 0)
                {
                    var parameter = Expression.Parameter(typeof(Product), "p");
                    Expression? combined = null;
                    var containsMethod = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;

                    var nameProp = Expression.Property(parameter, nameof(Product.Name));
                    var categoryProp = Expression.Property(parameter, nameof(Product.Category));
                    var brandProp = Expression.Property(parameter, nameof(Product.Brand));

                    foreach (var term in expandedTerms)
                    {
                        var nameExpr = BuildFieldMatchExpression(nameProp, term);

                        var catNameProp = Expression.Property(categoryProp, nameof(Category.Name));
                        var catNotNull = Expression.NotEqual(categoryProp, Expression.Constant(null, typeof(Category)));
                        var catFieldExpr = BuildFieldMatchExpression(catNameProp, term);
                        var catExpr = Expression.AndAlso(catNotNull, catFieldExpr);

                        var brandNameProp = Expression.Property(brandProp, nameof(Brand.Name));
                        var brandNotNull = Expression.NotEqual(brandProp, Expression.Constant(null, typeof(Brand)));
                        var brandFieldExpr = BuildFieldMatchExpression(brandNameProp, term);
                        var brandExpr = Expression.AndAlso(brandNotNull, brandFieldExpr);

                        var termCondition = Expression.OrElse(nameExpr, Expression.OrElse(catExpr, brandExpr));
                        combined = combined == null ? termCondition : Expression.OrElse(combined, termCondition);
                    }

                    if (combined != null)
                    {
                        var lambda = Expression.Lambda<Func<Product, bool>>(combined, parameter);
                        dbQuery = dbQuery.Where(lambda);
                    }
                }
                else
                {
                    dbQuery = dbQuery.Where(p =>
                        p.Name.Contains(query.SearchTerm) ||
                        (p.Category != null && p.Category.Name.Contains(query.SearchTerm)) ||
                        (p.Brand != null && p.Brand.Name.Contains(query.SearchTerm))
                    );
                }
            }

            var list = await dbQuery
                .Take(takeLimit)
                .Select(p => new Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    ImageUrl = p.ImageUrl,
                    Price = p.Price,
                    DiscountPrice = p.DiscountPrice,
                    BrandName = p.Brand != null ? p.Brand.Name : "",
                    UnitSize = p.UnitSize,
                    CategoryName = p.Category != null ? p.Category.Name : ""
                })
                .ToListAsync();

            foreach (var item in list)
            {
                item.ImageUrl = ResolveImageUrl(item.ImageUrl);
            }

            return list;
        }

        public async Task<ProductDetailsDto?> GetProductByIdAsync(int id)
        {
            var product = await _dbContext.Products
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.Variants)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (product == null) return null;

            decimal basePrice = product.Price;
            decimal baseDiscount = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;
            string unit = string.IsNullOrEmpty(product.UnitSize) ? "1 Unit" : product.UnitSize;

            var variants = new List<ProductVariantDto>();

            // 1. If database has real registered variants for this product, use them
            if (product.Variants != null && product.Variants.Count > 0)
            {
                foreach (var v in product.Variants)
                {
                    decimal vDisc = v.DiscountPrice > 0 ? v.DiscountPrice : v.Price;
                    decimal savings = v.Price - vDisc;
                    string badge = savings > 0 ? $"Save ₹{Math.Round(savings, 0)}" : "";

                    variants.Add(new ProductVariantDto
                    {
                        Id = v.Id,
                        UnitSize = v.UnitSize,
                        Price = v.Price,
                        DiscountPrice = vDisc,
                        SavingsBadge = badge,
                        IsDefault = v.IsDefault
                    });
                }
            }
            else
            {
                // 2. Single item (No fake multi-packs generated)
                decimal savings = basePrice - baseDiscount;
                string badge = savings > 0 ? $"Save ₹{Math.Round(savings, 0)}" : "";

                variants.Add(new ProductVariantDto
                {
                    Id = product.Id,
                    UnitSize = unit,
                    Price = basePrice,
                    DiscountPrice = baseDiscount,
                    SavingsBadge = badge,
                    IsDefault = true
                });
            }

            decimal discountPercent = basePrice > 0 && baseDiscount < basePrice
                ? Math.Round(((basePrice - baseDiscount) / basePrice) * 100, 0)
                : 0;

            string savingsText = basePrice > baseDiscount
                ? $"Save ₹{Math.Round(basePrice - baseDiscount, 2)}"
                : "Best Price";

            var resolvedImg = ResolveImageUrl(product.ImageUrl);
            var detailsDto = new ProductDetailsDto
            {
                Id = product.Id,
                Name = product.Name,
                Description = string.IsNullOrEmpty(product.Description) ? $"{product.Name} - Premium quality grocery delivered fresh to your doorstep." : product.Description,
                Price = product.Price,
                DiscountPrice = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price,
                ImageUrl = resolvedImg ?? "",
                UnitSize = unit,
                BrandName = product.Brand != null ? product.Brand.Name : "Generic",
                CategoryName = product.Category != null ? product.Category.Name : "General",
                IsBestSelling = product.IsBestSelling,
                IsExclusive = product.IsExclusive,
                Variants = variants
            };

            return detailsDto;
        }

        public async Task<Models.ProCatBranOrdAddPay.DTO.Product.ProductCreateDto> CreateProductAsync(Models.ProCatBranOrdAddPay.DTO.Product.ProductCreateDto dto, string userId)
        {
            var sellers = await _sellerRepository.GetAsync(
                s => s.UserId == userId,
                s => s
            );

            var seller = sellers.FirstOrDefault();
            if (seller == null)
                throw new Exception("User is not a seller.");

            if (!seller.IsApproved)
                throw new Exception("Seller is not approved yet.");

            var product = new Product
            {
                Name = dto.Title,
                ImageUrl = dto.ImageUrl,
                CategoryId = dto.CategoryId,
                BrandId = dto.BrandId,
                SellerId = seller.Id,
                Price = dto.Price,
                DiscountPrice = dto.DiscountPrice,
                UnitSize = dto.UnitSize,
                Description = dto.Description,
                IsBestSelling = dto.IsBestSelling,
                IsExclusive = dto.IsExclusive,
                CreatedAt = DateTime.UtcNow
            };

            await _productRepository.AddAsync(product);
            return dto;
        }

        public async Task<bool> DeleteProductAsync(int id)
        {
            var product = await _productRepository.GetByIdAsync(id);
            if (product == null) return false;

            _productRepository.Delete(product);
            return true;
        }

        public async Task<FrequentlyBoughtBundleDto?> GetFrequentlyBoughtBundleAsync(int productId)
        {
            // 1. Fetch the primary requested product
            var targetProduct = await _dbContext.Products
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == productId);

            if (targetProduct == null) return null;

            // 2. Data Mining: Query past orders containing this product
            var coOccurredProductIds = await _dbContext.OrderItems
                .Where(oi => oi.ProductId == productId)
                .Select(oi => oi.OrderId)
                .Distinct()
                .SelectMany(orderId => _dbContext.OrderItems
                    .Where(oi => oi.OrderId == orderId && oi.ProductId != productId)
                    .Select(oi => oi.ProductId))
                .GroupBy(id => id)
                .OrderByDescending(g => g.Count())
                .Select(g => g.Key)
                .Take(2)
                .ToListAsync();

            List<Product> bundleProducts = new List<Product>();

            if (coOccurredProductIds.Count > 0)
            {
                bundleProducts = await _dbContext.Products
                    .Include(p => p.Brand)
                    .Include(p => p.Category)
                    .Where(p => coOccurredProductIds.Contains(p.Id))
                    .ToListAsync();
            }

            // 3. Fallback: Category Matrix Pairing if no or insufficient order history
            if (bundleProducts.Count < 2)
            {
                var needed = 2 - bundleProducts.Count;
                var existingIds = bundleProducts.Select(b => b.Id).Append(productId).ToList();

                var fallbackQuery = _dbContext.Products
                    .Include(p => p.Brand)
                    .Include(p => p.Category)
                    .Where(p => !existingIds.Contains(p.Id));

                // Smart Category Pairing Rules
                string categoryName = targetProduct.Category?.Name ?? "";

                if (categoryName.Contains("Dairy", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackQuery = fallbackQuery.Where(p => p.Category!.Name.Contains("Snack") || p.Category!.Name.Contains("Staple") || p.Category!.Name.Contains("Bakery") || p.Category!.Name.Contains("Beverage"));
                }
                else if (categoryName.Contains("Snack", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackQuery = fallbackQuery.Where(p => p.Category!.Name.Contains("Beverage") || p.Category!.Name.Contains("Instant") || p.Category!.Name.Contains("Dairy"));
                }
                else if (categoryName.Contains("Staple", StringComparison.OrdinalIgnoreCase) || categoryName.Contains("Atta", StringComparison.OrdinalIgnoreCase))
                {
                    fallbackQuery = fallbackQuery.Where(p => p.Category!.Name.Contains("Oil") || p.Category!.Name.Contains("Spice") || p.Category!.Name.Contains("Dal") || p.Category!.Name.Contains("Rice"));
                }

                var fallbackItems = await fallbackQuery
                    .OrderBy(p => p.Id)
                    .Take(needed)
                    .ToListAsync();

                // If still needed, take any best selling products
                if (fallbackItems.Count < needed)
                {
                    var extraNeeded = needed - fallbackItems.Count;
                    var exclude = existingIds.Concat(fallbackItems.Select(f => f.Id)).ToList();
                    var extraItems = await _dbContext.Products
                        .Include(p => p.Brand)
                        .Include(p => p.Category)
                        .Where(p => !exclude.Contains(p.Id))
                        .Take(extraNeeded)
                        .ToListAsync();
                    fallbackItems.AddRange(extraItems);
                }

                bundleProducts.AddRange(fallbackItems);
            }

            var mainDto = new GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto
            {
                Id = targetProduct.Id,
                Name = targetProduct.Name,
                ImageUrl = ResolveImageUrl(targetProduct.ImageUrl) ?? "",
                Price = targetProduct.Price,
                DiscountPrice = targetProduct.DiscountPrice > 0 ? targetProduct.DiscountPrice : targetProduct.Price,
                BrandName = targetProduct.Brand?.Name ?? "",
                UnitSize = targetProduct.UnitSize ?? "",
                CategoryName = targetProduct.Category?.Name ?? ""
            };

            var bundleDtos = bundleProducts.Select(p => new GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product.ProductListItemDto
            {
                Id = p.Id,
                Name = p.Name,
                ImageUrl = ResolveImageUrl(p.ImageUrl) ?? "",
                Price = p.Price,
                DiscountPrice = p.DiscountPrice > 0 ? p.DiscountPrice : p.Price,
                BrandName = p.Brand?.Name ?? "",
                UnitSize = p.UnitSize ?? "",
                CategoryName = p.Category?.Name ?? ""
            }).ToList();

            // 4. Calculate Bundle Financials
            decimal totalOriginalPrice = mainDto.Price + bundleDtos.Sum(b => b.Price);
            decimal totalBundlePrice = mainDto.DiscountPrice + bundleDtos.Sum(b => b.DiscountPrice);

            // Apply an additional 5% Smart Bundle Incentive
            decimal bundleIncentivePrice = Math.Round(totalBundlePrice * 0.95m, 2);
            decimal totalSavings = totalOriginalPrice - bundleIncentivePrice;

            return new FrequentlyBoughtBundleDto
            {
                MainProduct = mainDto,
                BundleItems = bundleDtos,
                TotalOriginalPrice = totalOriginalPrice,
                TotalBundlePrice = bundleIncentivePrice,
                TotalSavings = totalSavings
            };
        }

        private static Expression BuildFieldMatchExpression(Expression fieldProp, string term)
        {
            var startsWithMethod = typeof(string).GetMethod(nameof(string.StartsWith), new[] { typeof(string) })!;
            var containsMethod = typeof(string).GetMethod(nameof(string.Contains), new[] { typeof(string) })!;
            var toLowerMethod = typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!;

            var lowerField = Expression.Call(fieldProp, toLowerMethod);
            var lowerTerm = term.ToLower();

            if (lowerTerm.Length <= 3)
            {
                var termConst = Expression.Constant(lowerTerm, typeof(string));
                var spaceBeforeConst = Expression.Constant(" " + lowerTerm, typeof(string));
                var spaceAfterConst = Expression.Constant(lowerTerm + " ", typeof(string));
                var pluralConst = Expression.Constant(lowerTerm + "s", typeof(string));

                var startsWith = Expression.Call(lowerField, startsWithMethod, termConst);
                var containsSpaceBefore = Expression.Call(lowerField, containsMethod, spaceBeforeConst);
                var containsSpaceAfter = Expression.Call(lowerField, containsMethod, spaceAfterConst);
                var containsPlural = Expression.Call(lowerField, containsMethod, pluralConst);

                return Expression.OrElse(
                    Expression.OrElse(startsWith, containsSpaceBefore),
                    Expression.OrElse(containsSpaceAfter, containsPlural)
                );
            }
            else
            {
                var termConst = Expression.Constant(lowerTerm, typeof(string));
                return Expression.Call(lowerField, containsMethod, termConst);
            }
        }
    }
}