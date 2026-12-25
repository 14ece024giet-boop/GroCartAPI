using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using GroCartAPI.Database;
using GroCartAPI.Models.Constants;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Helper
{
    public static class CatalogNormalizationHelper
    {
        public static string NormalizeKey(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return string.Empty;
            return Regex.Replace(value.Trim().ToLowerInvariant(), @"\s+", " ");
        }

        public static string NormalizeUnitSize(string? unitSize)
        {
            if (string.IsNullOrWhiteSpace(unitSize)) return string.Empty;
            string clean = Regex.Replace(unitSize.Trim().ToLowerInvariant(), @"\s+", "");
            clean = clean.Replace("grams", "g").Replace("gram", "g").Replace("gms", "g").Replace("gm", "g");
            clean = clean.Replace("kgs", "kg").Replace("kilogram", "kg");
            clean = clean.Replace("mls", "ml").Replace("millilitre", "ml");
            clean = clean.Replace("liters", "l").Replace("litre", "l").Replace("ltr", "l");
            clean = clean.Replace("pieces", "pcs").Replace("piece", "pcs");
            return clean;
        }

        public static bool IsRealNumericBarcode(string? barcode)
        {
            if (string.IsNullOrWhiteSpace(barcode)) return false;
            string clean = barcode.Trim();
            if (clean.StartsWith("PACK", StringComparison.OrdinalIgnoreCase)) return false;
            return clean.Length >= 8 && clean.Length <= 14 && clean.All(char.IsDigit);
        }

        public static DateTime? ParseFlexibleDate(string? rawDate)
        {
            if (string.IsNullOrWhiteSpace(rawDate)) return null;
            string cleaned = rawDate.Trim();

            string[] formats =
            {
                "dd/MM/yyyy", "d/M/yyyy", "dd-MM-yyyy", "d-M-yyyy",
                "yyyy-MM-dd", "MM/yyyy", "M/yyyy", "MM-yyyy",
                "MMM yyyy", "MMMM yyyy", "dd MMM yyyy", "dd/MM/yy"
            };

            if (DateTime.TryParseExact(cleaned, formats, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
            {
                return DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
            }

            if (DateTime.TryParse(cleaned, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var fallback))
            {
                return DateTime.SpecifyKind(fallback, DateTimeKind.Utc);
            }

            return null;
        }

        public static async Task<Brand> ResolveOrCreateBrandAsync(
            ApplicationDbContext db,
            string? brandName,
            CancellationToken cancellationToken = default)
        {
            string trimmed = string.IsNullOrWhiteSpace(brandName) ? "Generic" : Regex.Replace(brandName.Trim(), @"\s+", " ");
            string normalized = NormalizeKey(trimmed);

            var candidates = await db.Brands.ToListAsync(cancellationToken);
            var existing = candidates.FirstOrDefault(b => NormalizeKey(b.Name) == normalized);
            if (existing != null) return existing;

            var created = new Brand { Name = trimmed };
            db.Brands.Add(created);
            await db.SaveChangesAsync(cancellationToken);
            return created;
        }

        public static string InferSectionSlugFromCategory(string? categoryName)
            => InferSectionSlugFromProductAndCategory(categoryName, null);

        public static string InferSectionSlugFromProductAndCategory(string? categoryName, string? productTitle)
        {
            string normCat = NormalizeKey(categoryName);
            string normTitle = NormalizeKey(productTitle);

            if (!string.IsNullOrWhiteSpace(normCat))
            {
                if (normCat.Contains("stationer") || normCat.Contains("stationary") || normCat.Contains("notebook") ||
                    normCat.Contains("pen") || normCat.Contains("pencil") || normCat.Contains("office") ||
                    normCat.Contains("book") || normCat.Contains("art") || normCat.Contains("craft"))
                    return "stationery";

                if (normCat.Contains("sport") || normCat.Contains("fitness") || normCat.Contains("cricket") ||
                    normCat.Contains("football") || normCat.Contains("badminton") || normCat.Contains("gym") ||
                    normCat.Contains("yoga") || normCat.Contains("cycling"))
                    return "sports";

                if (normCat.Contains("electron") || normCat.Contains("mobile") || normCat.Contains("charger") ||
                    normCat.Contains("cable") || normCat.Contains("headphone") || normCat.Contains("gadget"))
                    return "electronics";

                if (normCat.Contains("pharma") || normCat.Contains("medicine") || normCat.Contains("first aid") ||
                    normCat.Contains("supplement"))
                    return "pharmacy";
            }

            if (!string.IsNullOrWhiteSpace(normTitle))
            {
                string[] stationeryTerms =
                    ["notebook", "exercise book", "register", "ball pen", "gel pen", "fountain pen", "pencil box", "geometry box", "highlighter", "stapler", "sticky note", "a4 sheet", "clipboard", "sketch pen", "crayons"];
                if (stationeryTerms.Any(t => normTitle.Contains(t, StringComparison.Ordinal)))
                    return "stationery";

                string[] sportsTerms =
                    ["cricket bat", "cricket ball", "badminton racket", "tennis racket", "football", "basketball", "volleyball", "dumbbell", "yoga mat", "skipping rope", "shuttlecock"];
                if (sportsTerms.Any(t => normTitle.Contains(t, StringComparison.Ordinal)))
                    return "sports";

                string[] electronicsTerms =
                    ["usb cable", "charging cable", "power bank", "earbuds", "earphones", "bluetooth speaker", "phone charger"];
                if (electronicsTerms.Any(t => normTitle.Contains(t, StringComparison.Ordinal)))
                    return "electronics";
            }

            return "grocery";
        }

        public static async Task<Section> ResolveSectionAsync(
            ApplicationDbContext db,
            int? sectionId = null,
            string? sectionName = null,
            string? categoryNameFallback = null,
            CancellationToken cancellationToken = default)
        {
            if (sectionId.HasValue && sectionId.Value > 0)
            {
                var byId = await db.Sections.FirstOrDefaultAsync(s => s.Id == sectionId.Value, cancellationToken);
                if (byId != null) return byId;
            }

            if (!string.IsNullOrWhiteSpace(sectionName))
            {
                string normSec = NormalizeKey(sectionName);
                var allSections = await db.Sections.ToListAsync(cancellationToken);
                var match = allSections.FirstOrDefault(s =>
                    NormalizeKey(s.Name) == normSec || NormalizeKey(s.Slug) == normSec);
                if (match != null) return match;
            }

            string inferredSlug = InferSectionSlugFromCategory(categoryNameFallback);
            var existingBySlug = await db.Sections.FirstOrDefaultAsync(s => s.Slug == inferredSlug, cancellationToken);
            if (existingBySlug != null) return existingBySlug;

            // Create missing Section dynamically if DB wasn't seeded yet
            string displayName = char.ToUpperInvariant(inferredSlug[0]) + inferredSlug[1..];
            var created = new Section
            {
                Name = displayName,
                Slug = inferredSlug,
                IsActive = true,
                DisplayOrder = 10
            };
            db.Sections.Add(created);
            await db.SaveChangesAsync(cancellationToken);
            return created;
        }

        public static async Task<Category> ResolveOrCreateCategoryAsync(
            ApplicationDbContext db,
            string? categoryName,
            CancellationToken cancellationToken = default)
            => await ResolveOrCreateCategoryAsync(db, categoryName, null, null, cancellationToken);

        public static async Task<Category> ResolveOrCreateCategoryAsync(
            ApplicationDbContext db,
            string? categoryName,
            int? explicitSectionId,
            string? explicitSectionName,
            CancellationToken cancellationToken = default)
        {
            string trimmed = string.IsNullOrWhiteSpace(categoryName) ? "General Grocery" : Regex.Replace(categoryName.Trim(), @"\s+", " ");
            string normalized = NormalizeKey(trimmed);

            var candidates = await db.Categories.Include(c => c.Section).ToListAsync(cancellationToken);
            var existing = candidates.FirstOrDefault(c => NormalizeKey(c.Name) == normalized);
            if (existing != null)
            {
                if (existing.SectionId == null)
                {
                    var sec = await ResolveSectionAsync(db, explicitSectionId, explicitSectionName, trimmed, cancellationToken);
                    existing.SectionId = sec.Id;
                    existing.Section = sec;
                    await db.SaveChangesAsync(cancellationToken);
                }
                return existing;
            }

            var targetSection = await ResolveSectionAsync(db, explicitSectionId, explicitSectionName, trimmed, cancellationToken);
            var created = new Category
            {
                Name = trimmed,
                SectionId = targetSection.Id,
                Section = targetSection,
                MinMarginPercent = 10m,
                TargetMarginPercent = 15m,
                HighMarginPercent = 20m,
                ProfileType = CategoryProfileType.DefaultGeneralFMCG
            };
            db.Categories.Add(created);
            await db.SaveChangesAsync(cancellationToken);
            return created;
        }

        public static async Task<(bool IsAllowed, string? ErrorMessage, List<Section> AllowedSections)> CheckSellerSectionPermissionAsync(
            ApplicationDbContext db,
            Guid sellerId,
            int? targetSectionId,
            string? targetSectionName,
            CancellationToken cancellationToken = default)
        {
            var allowedSections = await db.SellerSections
                .AsNoTracking()
                .Include(ss => ss.Section)
                .Where(ss => ss.SellerId == sellerId && ss.Section != null && ss.Section.IsActive)
                .Select(ss => ss.Section!)
                .OrderBy(s => s.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync(cancellationToken);

            if (allowedSections.Count == 0)
            {
                return (false,
                    "Your store does not have any Admin-approved Sections yet. Please contact Admin to enable allowed sections (e.g., Grocery, Stationery, Sports).",
                    allowedSections);
            }

            if (targetSectionId.HasValue && allowedSections.Any(s => s.Id == targetSectionId.Value))
            {
                return (true, null, allowedSections);
            }

            string allowedList = string.Join(", ", allowedSections.Select(s => s.Name));
            string targetDisplay = string.IsNullOrWhiteSpace(targetSectionName) ? "this section" : $"'{targetSectionName}'";
            return (false,
                $"Section not allowed: Your shop is only permitted to sell in [{allowedList}]. You cannot sell or manage {targetDisplay} items.",
                allowedSections);
        }

        public static async Task<MasterProduct?> FindExistingMasterAsync(
            ApplicationDbContext db,
            string? barcode,
            string? brandName,
            string? productName,
            string? unitSize,
            bool asNoTracking = true,
            CancellationToken cancellationToken = default)
        {
            IQueryable<MasterProduct> query = db.MasterProducts
                .Include(m => m.Brand)
                .Include(m => m.Category);

            if (asNoTracking) query = query.AsNoTracking();

            // 1. Primary lookup by barcode (always prioritize exact barcode if provided)
            if (!string.IsNullOrWhiteSpace(barcode))
            {
                string cleanBarcode = barcode.Trim();
                bool isPackPlaceholder = cleanBarcode.StartsWith("PACK", StringComparison.OrdinalIgnoreCase);
                if (!isPackPlaceholder)
                {
                    var byBarcode = await query.FirstOrDefaultAsync(m => m.Barcode == cleanBarcode, cancellationToken);
                    if (byBarcode != null)
                    {
                        // If pack size is specified and differs significantly, don't force-collide different weights unless exact match
                        if (string.IsNullOrWhiteSpace(unitSize) ||
                            string.IsNullOrWhiteSpace(byBarcode.UnitSize) ||
                            NormalizeUnitSize(byBarcode.UnitSize) == NormalizeUnitSize(unitSize))
                        {
                            return byBarcode;
                        }
                    }
                }
            }

            // 2. Secondary strict normalized match on (Brand + Name + UnitSize)
            string normName = NormalizeKey(productName);
            if (string.IsNullOrWhiteSpace(normName)) return null;

            string normBrand = NormalizeKey(brandName);
            string normUnit = NormalizeUnitSize(unitSize);

            var nameCandidates = await query
                .Where(m => m.Name.ToLower() == normName)
                .ToListAsync(cancellationToken);

            if (nameCandidates.Count == 0) return null;

            return nameCandidates.FirstOrDefault(m =>
            {
                bool brandMatch = string.IsNullOrWhiteSpace(normBrand) || normBrand == "generic" ||
                                  NormalizeKey(m.Brand?.Name) == normBrand;
                bool unitMatch = string.IsNullOrWhiteSpace(normUnit) || normUnit == "1unit" ||
                                 string.IsNullOrWhiteSpace(m.UnitSize) ||
                                 NormalizeUnitSize(m.UnitSize) == normUnit;
                return brandMatch && unitMatch;
            });
        }

        public static async Task<Product?> FindExistingSellerProductAsync(
            ApplicationDbContext db,
            Guid sellerId,
            int? masterProductId,
            string? barcode,
            string? productName,
            string? unitSize,
            bool asNoTracking = true,
            CancellationToken cancellationToken = default)
        {
            IQueryable<Product> query = db.Products
                .Include(p => p.Brand)
                .Include(p => p.Category)
                .Include(p => p.MasterProduct)
                .Where(p => p.SellerId == sellerId);

            if (asNoTracking) query = query.AsNoTracking();

            var sellerProducts = await query.ToListAsync(cancellationToken);
            if (sellerProducts.Count == 0) return null;

            string normUnit = NormalizeUnitSize(unitSize);
            bool hasUnit = !string.IsNullOrWhiteSpace(normUnit) && normUnit != "1unit";

            // 1. Match by MasterProductId + UnitSize
            if (masterProductId.HasValue && masterProductId.Value > 0)
            {
                var byMaster = sellerProducts.FirstOrDefault(p =>
                    p.MasterProductId == masterProductId.Value &&
                    (!hasUnit || string.IsNullOrWhiteSpace(p.UnitSize) || NormalizeUnitSize(p.UnitSize) == normUnit));
                if (byMaster != null) return byMaster;
            }

            // 2. Match by Barcode (direct or via linked MasterProduct) + optional UnitSize
            if (!string.IsNullOrWhiteSpace(barcode) && !barcode.Trim().StartsWith("PACK", StringComparison.OrdinalIgnoreCase))
            {
                string cleanBc = barcode.Trim();
                var byBarcode = sellerProducts.FirstOrDefault(p =>
                    (string.Equals(p.Barcode?.Trim(), cleanBc, StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(p.MasterProduct?.Barcode?.Trim(), cleanBc, StringComparison.OrdinalIgnoreCase)) &&
                    (!hasUnit || string.IsNullOrWhiteSpace(p.UnitSize) || NormalizeUnitSize(p.UnitSize) == normUnit));
                if (byBarcode != null) return byBarcode;
            }

            // 3. Fallback strict match by normalized (ProductName + UnitSize)
            string normName = NormalizeKey(productName);
            if (!string.IsNullOrWhiteSpace(normName))
            {
                return sellerProducts.FirstOrDefault(p =>
                    NormalizeKey(p.Name) == normName &&
                    (!hasUnit || string.IsNullOrWhiteSpace(p.UnitSize) || NormalizeUnitSize(p.UnitSize) == normUnit));
            }

            return null;
        }
    }
}
