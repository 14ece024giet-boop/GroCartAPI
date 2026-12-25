using System.Linq.Expressions;
using GroCartAPI.Database;
using GroCartAPI.Helper;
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
        private readonly IContentSafetyService _safetyService;
        private readonly IFlashSalePricingService _flashSalePricing;

        public ProductService(
            IGenericRepository<Product> productRepository,
            IGenericRepository<Seller> sellerRepository,
            ApplicationDbContext dbContext,
            ISearchSynonymService synonymService,
            IHttpContextAccessor httpContextAccessor,
            IContentSafetyService safetyService,
            IFlashSalePricingService flashSalePricing)
        {
            _productRepository = productRepository;
            _sellerRepository = sellerRepository;
            _dbContext = dbContext;
            _synonymService = synonymService;
            _httpContextAccessor = httpContextAccessor;
            _safetyService = safetyService;
            _flashSalePricing = flashSalePricing;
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
                .Include(p => p.Category)
                    .ThenInclude(c => c!.Section)
                .Where(p => p.IsApprovedByAdmin || p.MasterProductId != null);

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

            if (query.SectionId.HasValue && query.SectionId.Value > 0)
            {
                dbQuery = dbQuery.Where(p => p.Category != null && p.Category.SectionId == query.SectionId.Value);
            }

            if (!string.IsNullOrWhiteSpace(query.Section))
            {
                string secLower = query.Section.Trim().ToLower();
                dbQuery = dbQuery.Where(p => p.Category != null && p.Category.Section != null &&
                    (p.Category.Section.Slug.ToLower() == secLower || p.Category.Section.Name.ToLower() == secLower));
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
                    CategoryName = p.Category != null ? p.Category.Name : "",
                    SectionId = p.Category != null ? p.Category.SectionId : null,
                    SectionName = p.Category != null && p.Category.Section != null ? p.Category.Section.Name : null,
                    CommissionPercent = p.CommissionPercent,
                    MasterProductCommissionPercent = p.MasterProduct != null ? p.MasterProduct.CommissionPercent : null,
                    SellerName = p.Seller != null ? p.Seller.StoreName : null,
                    StockQuantity = p.StockQuantity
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
                .FirstOrDefaultAsync(p => p.Id == id && (p.IsApprovedByAdmin || p.MasterProductId != null));

            if (product == null) return null;

            decimal basePrice = product.Price;
            decimal baseDiscount = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price;
            var (_, dealMap) = await _flashSalePricing.GetActiveDealMapAsync(new[] { product.Id });
            if (dealMap.TryGetValue(product.Id, out var flashDeal) &&
                flashDeal.DealPrice is > 0 &&
                (flashDeal.AllocatedQuantity <= 0 || flashDeal.SoldQuantity < flashDeal.AllocatedQuantity))
            {
                baseDiscount = flashDeal.DealPrice.Value;
            }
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
                        IsDefault = v.IsDefault,
                        StockQuantity = v.StockQuantity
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
                    IsDefault = true,
                    StockQuantity = product.StockQuantity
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
                DiscountPrice = baseDiscount,
                ImageUrl = resolvedImg ?? "",
                UnitSize = unit,
                BrandName = product.Brand != null ? product.Brand.Name : "Generic",
                CategoryName = product.Category != null ? product.Category.Name : "General",
                IsBestSelling = product.IsBestSelling,
                IsExclusive = product.IsExclusive,
                StockQuantity = product.StockQuantity,
                Variants = variants
            };

            return detailsDto;
        }

        public async Task<ProductCreateResultDto> CreateProductAsync(Models.ProCatBranOrdAddPay.DTO.Product.ProductCreateDto dto, string userId)
        {
            // 🛡️ Content Safety & Profanity Guardrail Check
            var (isSafe, reason) = _safetyService.ValidateProductContent(dto.Title, dto.Description, null);
            if (!isSafe)
            {
                throw new ArgumentException(reason ?? "Product content failed safety guidelines.");
            }

            var sellers = await _sellerRepository.GetAsync(
                s => s.UserId == userId,
                s => s
            );

            var seller = sellers.FirstOrDefault();
            if (seller == null)
            {
                var grocerySection = await _dbContext.Sections.FirstOrDefaultAsync(s => s.Slug == "grocery")
                    ?? await CatalogNormalizationHelper.ResolveSectionAsync(_dbContext, null, "Grocery");

                seller = new Seller
                {
                    Id = Guid.NewGuid(),
                    UserId = userId,
                    StoreName = "My Grocery Store",
                    IsApproved = true,
                    ApprovedAt = DateTime.UtcNow,
                    ApprovedBy = "SystemAutoApproved"
                };
                await _sellerRepository.AddAsync(seller);

                if (grocerySection != null)
                {
                    _dbContext.SellerSections.Add(new SellerSection
                    {
                        SellerId = seller.Id,
                        SectionId = grocerySection.Id,
                        AllowedAt = DateTime.UtcNow,
                        AllowedBy = "SystemDefaultGrocery"
                    });
                    await _dbContext.SaveChangesAsync();
                }
            }

            // Resolve Category cleanly from CategoryId or CategoryName (including Section association)
            Category? resolvedCategory = null;
            if (dto.CategoryId > 0)
            {
                resolvedCategory = await _dbContext.Categories
                    .Include(c => c.Section)
                    .FirstOrDefaultAsync(c => c.Id == dto.CategoryId);
            }

            if (resolvedCategory == null && !string.IsNullOrWhiteSpace(dto.CategoryName))
            {
                resolvedCategory = await CatalogNormalizationHelper.ResolveOrCreateCategoryAsync(
                    _dbContext,
                    dto.CategoryName,
                    dto.SectionId,
                    dto.SectionName);
            }

            if (resolvedCategory == null)
            {
                resolvedCategory = await _dbContext.Categories
                    .Include(c => c.Section)
                    .FirstOrDefaultAsync();
            }

            int resolvedCategoryId = resolvedCategory?.Id ?? 1;

            // Existing category's Section always wins; also prevent Grocery-only sellers relabeling clear Stationery/Sports titles
            string titleInferredSlug = CatalogNormalizationHelper.InferSectionSlugFromProductAndCategory(
                resolvedCategory?.Name ?? dto.CategoryName,
                dto.Title);

            int? targetSectionId = resolvedCategory?.SectionId ?? dto.SectionId;
            string? targetSectionName = resolvedCategory?.Section?.Name ?? dto.SectionName;

            if (titleInferredSlug != "grocery")
            {
                var inferredSec = await CatalogNormalizationHelper.ResolveSectionAsync(_dbContext, null, titleInferredSlug, null);
                targetSectionId = inferredSec.Id;
                targetSectionName = inferredSec.Name;
            }
            else if (!targetSectionId.HasValue || string.IsNullOrWhiteSpace(targetSectionName))
            {
                var resolvedSection = await CatalogNormalizationHelper.ResolveSectionAsync(
                    _dbContext,
                    targetSectionId,
                    targetSectionName,
                    resolvedCategory?.Name ?? dto.CategoryName);
                targetSectionId = resolvedSection.Id;
                targetSectionName = resolvedSection.Name;
                if (resolvedCategory != null && resolvedCategory.SectionId == null)
                {
                    resolvedCategory.SectionId = resolvedSection.Id;
                    await _dbContext.SaveChangesAsync();
                }
            }

            // 🛡️ STRICT ADMIN SECTION CHECK: Seller can only add/manage products inside Admin-approved Sections
            var (isSectionAllowed, sectionError, _) = await CatalogNormalizationHelper.CheckSellerSectionPermissionAsync(
                _dbContext,
                seller.Id,
                targetSectionId,
                targetSectionName);

            if (!isSectionAllowed)
            {
                return new ProductCreateResultDto
                {
                    Success = false,
                    Message = sectionError ?? "Your store is not authorized for this section."
                };
            }

            // Resolve Brand cleanly from BrandId or BrandName
            int resolvedBrandId = dto.BrandId;
            if (resolvedBrandId <= 0 && !string.IsNullOrWhiteSpace(dto.BrandName))
            {
                var brand = await CatalogNormalizationHelper.ResolveOrCreateBrandAsync(_dbContext, dto.BrandName);
                resolvedBrandId = brand.Id;
            }
            if (resolvedBrandId <= 0)
            {
                var firstBrand = await _dbContext.Brands.FirstOrDefaultAsync();
                resolvedBrandId = firstBrand?.Id ?? 1;
            }

            // Resolve MasterProduct link cleanly
            int? resolvedMasterId = dto.MasterProductId > 0 ? dto.MasterProductId : null;
            if (resolvedMasterId == null)
            {
                var masterMatch = await CatalogNormalizationHelper.FindExistingMasterAsync(
                    _dbContext,
                    dto.Barcode,
                    dto.BrandName,
                    dto.Title,
                    dto.UnitSize,
                    asNoTracking: true);

                if (masterMatch != null)
                {
                    resolvedMasterId = masterMatch.Id;
                }
            }

            // 🛡️ Duplicate Check in Seller's Store (unless seller explicitly flagged a different pack size)
            if (!dto.IsNewPackSize)
            {
                var existingSellerProd = await CatalogNormalizationHelper.FindExistingSellerProductAsync(
                    _dbContext,
                    seller.Id,
                    resolvedMasterId,
                    dto.Barcode,
                    dto.Title,
                    dto.UnitSize,
                    asNoTracking: false);

                if (existingSellerProd != null)
                {
                    if (dto.UpdateIfExists)
                    {
                        int addedQty = dto.StockQuantity ?? 0;
                        if (addedQty > 0) existingSellerProd.StockQuantity += addedQty;
                        if (dto.Price > 0) existingSellerProd.Price = dto.Price;
                        if (dto.DiscountPrice > 0) existingSellerProd.DiscountPrice = dto.DiscountPrice;
                        if (!string.IsNullOrWhiteSpace(dto.BatchNumber)) existingSellerProd.BatchNumber = dto.BatchNumber.Trim();
                        var mfg = CatalogNormalizationHelper.ParseFlexibleDate(dto.MfgDate);
                        var exp = CatalogNormalizationHelper.ParseFlexibleDate(dto.ExpiryDate);
                        if (mfg.HasValue) existingSellerProd.MfgDate = mfg;
                        if (exp.HasValue) existingSellerProd.ExpiryDate = exp;

                        var defaultVariant = await _dbContext.ProductVariants
                            .FirstOrDefaultAsync(v => v.ProductId == existingSellerProd.Id && v.IsDefault);
                        if (defaultVariant != null)
                        {
                            defaultVariant.StockQuantity = existingSellerProd.StockQuantity;
                            defaultVariant.Price = existingSellerProd.Price;
                            defaultVariant.DiscountPrice = existingSellerProd.DiscountPrice;
                        }

                        await _dbContext.SaveChangesAsync();

                        return new ProductCreateResultDto
                        {
                            Success = true,
                            AlreadyInStore = true,
                            Message = $"Updated existing store listing! Total stock is now {existingSellerProd.StockQuantity}.",
                            ProductId = existingSellerProd.Id,
                            MasterProductId = existingSellerProd.MasterProductId,
                            CurrentStock = existingSellerProd.StockQuantity,
                            CurrentPrice = existingSellerProd.Price,
                            CurrentDiscountPrice = existingSellerProd.DiscountPrice,
                            UnitSize = existingSellerProd.UnitSize,
                            Data = dto
                        };
                    }

                    return new ProductCreateResultDto
                    {
                        Success = false,
                        AlreadyInStore = true,
                        Message = $"'{existingSellerProd.Name}' ({existingSellerProd.UnitSize ?? "1 Unit"}) is already in your store with {existingSellerProd.StockQuantity} units in stock.",
                        ProductId = existingSellerProd.Id,
                        MasterProductId = existingSellerProd.MasterProductId,
                        CurrentStock = existingSellerProd.StockQuantity,
                        CurrentPrice = existingSellerProd.Price,
                        CurrentDiscountPrice = existingSellerProd.DiscountPrice,
                        UnitSize = existingSellerProd.UnitSize
                    };
                }
            }

            int initialStock = dto.StockQuantity.HasValue && dto.StockQuantity.Value >= 0
                ? dto.StockQuantity.Value
                : 50;

            var product = new Product
            {
                Name = dto.Title.Trim(),
                ImageUrl = dto.ImageUrl,
                CategoryId = resolvedCategoryId,
                BrandId = resolvedBrandId,
                SellerId = seller.Id,
                MasterProductId = resolvedMasterId,
                Barcode = string.IsNullOrWhiteSpace(dto.Barcode) ? null : dto.Barcode.Trim(),
                SuggestedMrp = dto.SuggestedMrp ?? dto.Price,
                Price = dto.Price,
                DiscountPrice = dto.DiscountPrice > 0 ? dto.DiscountPrice : dto.Price,
                UnitSize = string.IsNullOrWhiteSpace(dto.UnitSize) ? "1 Unit" : dto.UnitSize.Trim(),
                Description = dto.Description,
                StockQuantity = initialStock,
                BatchNumber = string.IsNullOrWhiteSpace(dto.BatchNumber) ? null : dto.BatchNumber.Trim(),
                MfgDate = CatalogNormalizationHelper.ParseFlexibleDate(dto.MfgDate),
                ExpiryDate = CatalogNormalizationHelper.ParseFlexibleDate(dto.ExpiryDate),
                IsMasterProduct = dto.IsMasterProduct,
                IsApprovedByAdmin = dto.IsApprovedByAdmin,
                IsBestSelling = dto.IsBestSelling,
                IsExclusive = dto.IsExclusive,
                CreatedAt = DateTime.UtcNow
            };

            await _productRepository.AddAsync(product);

            // Automatically create the initial default ProductVariant entry in dbo.ProductVariants
            try
            {
                var variant = new ProductVariant
                {
                    ProductId = product.Id,
                    UnitSize = !string.IsNullOrWhiteSpace(product.UnitSize) ? product.UnitSize : "1 Unit",
                    Price = product.Price,
                    DiscountPrice = product.DiscountPrice > 0 ? product.DiscountPrice : product.Price,
                    CostPrice = product.SuggestedMrp ?? product.Price,
                    StockQuantity = product.StockQuantity,
                    ImageUrl = product.ImageUrl,
                    IsDefault = true
                };
                _dbContext.ProductVariants.Add(variant);
                await _dbContext.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Non-blocking variant creation logging
                Console.WriteLine($"[ProductVariant Notice] Auto-create variant skipped: {ex.Message}");
            }

            return new ProductCreateResultDto
            {
                Success = true,
                AlreadyInStore = false,
                Message = "Product saved to your store successfully!",
                ProductId = product.Id,
                MasterProductId = product.MasterProductId,
                CurrentStock = product.StockQuantity,
                CurrentPrice = product.Price,
                CurrentDiscountPrice = product.DiscountPrice,
                UnitSize = product.UnitSize,
                Data = dto
            };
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