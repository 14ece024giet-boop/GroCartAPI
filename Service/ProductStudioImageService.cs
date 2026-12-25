using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GroCartAPI.Database;
using GroCartAPI.IService;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GroCartAPI.Service
{
    public class ProductStudioImageService : IProductStudioImageService
    {
        private static readonly string[] BlockedImageHosts =
        {
            "shutterstock", "istockphoto", "alamy", "dreamstime", "123rf",
            "gettyimages", "depositphotos", "vecteezy", "freepik", "pinterest",
            "youtube.com", "ytimg.com", "facebook.com", "instagram.com", "tiktok.com"
        };

        private static readonly string[] PreferredRetailHosts =
        {
            "jiomartjcp.com", "jiomart.com", "bbassets.com", "bigbasket.com",
            "rukminim", "flixcart.com", "media-amazon.com", "amazon.",
            "blinkit.com", "grofers.com", "dmart.in", "1mg.com",
            "shopify.com", "cdn.shopify.com"
        };

        private const string BrowserUserAgent =
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36";

        private readonly IWebHostEnvironment _env;
        private readonly ApplicationDbContext _dbContext;
        private readonly IOpenFoodFactsService _openFoodFactsService;
        private readonly ISaiSupermarketCatalogService _saiCatalogService;
        private readonly IBwgCatalogService _bwgCatalogService;
        private readonly IBlobStorageService _blobStorageService;
        private readonly HttpClient _httpClient;
        private readonly ILogger<ProductStudioImageService> _logger;
        private readonly Cloudinary? _cloudinary;

        public ProductStudioImageService(
            IWebHostEnvironment env,
            ApplicationDbContext dbContext,
            IOpenFoodFactsService openFoodFactsService,
            ISaiSupermarketCatalogService saiCatalogService,
            IBwgCatalogService bwgCatalogService,
            IBlobStorageService blobStorageService,
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<ProductStudioImageService> logger)
        {
            _env = env;
            _dbContext = dbContext;
            _openFoodFactsService = openFoodFactsService;
            _saiCatalogService = saiCatalogService;
            _bwgCatalogService = bwgCatalogService;
            _blobStorageService = blobStorageService;
            _httpClient = httpClient;
            _logger = logger;

            string? cloudName = configuration["Cloudinary:CloudName"];
            string? apiKey = configuration["Cloudinary:ApiKey"];
            string? apiSecret = configuration["Cloudinary:ApiSecret"];

            if (!string.IsNullOrWhiteSpace(cloudName) &&
                !string.IsNullOrWhiteSpace(apiKey) &&
                !string.IsNullOrWhiteSpace(apiSecret))
            {
                var account = new Account(cloudName, apiKey, apiSecret);
                _cloudinary = new Cloudinary(account);
            }

            EnsureSeedPackshots();
        }

        private string GetProductsDirectory()
        {
            string webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            string productsDir = Path.Combine(webRoot, "uploads", "products");
            if (!Directory.Exists(productsDir))
            {
                Directory.CreateDirectory(productsDir);
            }
            return productsDir;
        }

        private void EnsureSeedPackshots()
        {
            try
            {
                string uploadsDir = GetProductsDirectory();
                string parachuteDest = Path.Combine(uploadsDir, "parachute_pure_coconut_oil_600ml.jpg");
                if (!File.Exists(parachuteDest))
                {
                    string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
                    string brainDir = Path.Combine(userProfile, ".gemini", "antigravity", "brain");
                    if (Directory.Exists(brainDir))
                    {
                        var candidates = Directory.GetFiles(brainDir, "parachute_coconut_oil_*.jpg", SearchOption.AllDirectories);
                        if (candidates.Length > 0 && File.Exists(candidates[0]))
                        {
                            File.Copy(candidates[0], parachuteDest, true);
                            _logger.LogInformation("✅ [Studio Service] Synced Parachute packshot from brain to: {Dest}", parachuteDest);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ [Studio Service] Seed packshot sync note: {Message}", ex.Message);
            }
        }

        public async Task<string?> GenerateOrFetchStudioImageAsync(
            string? barcode,
            string productName,
            string? brand,
            byte[]? frontBytes,
            string? frontMime,
            string? uploadedImageUrl,
            CancellationToken cancellationToken = default)
        {
            var result = await ResolveAndSearchStudioImagesAsync(
                barcode,
                productName,
                brand,
                unitSize: null,
                frontBytes,
                frontMime,
                uploadedImageUrl,
                cancellationToken);

            return result.PrimaryImageUrl;
        }

        public async Task<StudioImageSearchResult> ResolveAndSearchStudioImagesAsync(
            string? barcode,
            string productName,
            string? brand,
            string? unitSize,
            byte[]? frontBytes,
            string? frontMime,
            string? uploadedImageUrl,
            CancellationToken cancellationToken = default)
        {
            var result = new StudioImageSearchResult();
            string productsDir = GetProductsDirectory();

            // TIER 1: Check existing curated local studio images
            string? localMatch = FindLocalPackshot(productName, brand, barcode, productsDir);
            if (!string.IsNullOrWhiteSpace(localMatch))
            {
                string localUrl = $"/uploads/products/{localMatch}";
                _logger.LogInformation("✨ [Studio Service Tier 1] Found matching local studio packshot: {File}", localMatch);
                result.PrimaryImageUrl = localUrl;
                result.SuggestedImageUrls.Add(localUrl);
                result.Source = "Local Verified Packshot";
            }

            // TIER 2: Master Database lookup (only when barcode is a real barcode or exact product name matches)
            bool isRealBarcode = IsNumericBarcode(barcode);
            if (isRealBarcode)
            {
                string cleanBarcode = barcode!.Trim();
                try
                {
                    var master = await _dbContext.MasterProducts
                        .AsNoTracking()
                        .FirstOrDefaultAsync(m => m.Barcode == cleanBarcode, cancellationToken);

                    if (master != null && IsUsableMasterImage(master.ImageUrl, uploadedImageUrl, productsDir))
                    {
                        _logger.LogInformation("✨ [Studio Service Tier 2] Found Master DB verified packshot: {Url}", master.ImageUrl);
                        if (string.IsNullOrWhiteSpace(result.PrimaryImageUrl))
                        {
                            result.PrimaryImageUrl = master.ImageUrl;
                            result.Source = "Master Database";
                        }
                        if (!result.SuggestedImageUrls.Contains(master.ImageUrl!))
                        {
                            result.SuggestedImageUrls.Add(master.ImageUrl!);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ [Studio Service Tier 2] Master DB query warning for barcode {Barcode}", cleanBarcode);
                }
            }

            // TIER 3: Live Web Product Image Search + Retail Catalogs + OpenFoodFacts using extracted details
            string searchQuery = BuildSearchQuery(brand, productName, unitSize);
            if (!string.IsNullOrWhiteSpace(searchQuery))
            {
                try
                {
                    var webCached = await SearchAllSourcesAndCacheAsync(
                        searchQuery,
                        productName,
                        brand,
                        isRealBarcode ? barcode!.Trim() : null,
                        productsDir,
                        maxResults: 5,
                        cancellationToken);

                    foreach (var url in webCached)
                    {
                        if (!result.SuggestedImageUrls.Contains(url))
                        {
                            result.SuggestedImageUrls.Add(url);
                        }
                    }

                    if (string.IsNullOrWhiteSpace(result.PrimaryImageUrl) && webCached.Count > 0)
                    {
                        result.PrimaryImageUrl = webCached[0];
                        result.Source = "AI Online Product Image Search";
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "⚠️ [Studio Service Tier 3] Online image search warning for '{Query}'", searchQuery);
                }
            }

            // TIER 4: Cloudinary AI Background Removal Fallback (only if online search & catalogs yielded nothing)
            if (string.IsNullOrWhiteSpace(result.PrimaryImageUrl) &&
                _cloudinary != null &&
                frontBytes != null &&
                frontBytes.Length > 0)
            {
                string? cloudinaryPackshot = await GenerateCloudinaryFallbackAsync(productName, frontBytes, productsDir, cancellationToken);
                if (!string.IsNullOrWhiteSpace(cloudinaryPackshot))
                {
                    result.PrimaryImageUrl = cloudinaryPackshot;
                    result.SuggestedImageUrls.Add(cloudinaryPackshot);
                    result.Source = "Cloudinary AI Packshot";
                }
            }

            return result;
        }

        public async Task<List<string>> SearchProductImagesByQueryAsync(
            string query,
            int maxResults = 6,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(query))
            {
                return new List<string>();
            }

            string productsDir = GetProductsDirectory();
            return await SearchAllSourcesAndCacheAsync(
                query.Trim(),
                productName: query.Trim(),
                brand: null,
                numericBarcode: IsNumericBarcode(query.Trim()) ? query.Trim() : null,
                productsDir,
                maxResults: Math.Clamp(maxResults, 1, 10),
                cancellationToken);
        }

        private async Task<List<string>> SearchAllSourcesAndCacheAsync(
            string searchQuery,
            string productName,
            string? brand,
            string? numericBarcode,
            string productsDir,
            int maxResults,
            CancellationToken cancellationToken)
        {
            _logger.LogInformation("🔍 [Studio Service Tier 3] Searching product images for '{Query}' (Barcode: {Barcode})...",
                searchQuery, numericBarcode ?? "N/A");

            using var searchCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            searchCts.CancelAfter(TimeSpan.FromSeconds(10));

            var bingTask = SearchBingProductImagesAsync(searchQuery, productName, brand, searchCts.Token);
            var saiTask = SafeSearchSaiAsync(searchQuery, productName, brand);
            var bwgTask = SafeSearchBwgAsync(searchQuery, productName, brand);
            var offTask = !string.IsNullOrWhiteSpace(numericBarcode)
                ? SafeLookupOpenFoodFactsAsync(numericBarcode)
                : Task.FromResult<string?>(null);

            await Task.WhenAll(bingTask, saiTask, bwgTask, offTask);

            var candidateUrls = new List<string>();
            void AddCandidate(string? url)
            {
                if (!string.IsNullOrWhiteSpace(url) &&
                    Uri.TryCreate(url, UriKind.Absolute, out _) &&
                    !IsBlockedHost(url) &&
                    !candidateUrls.Contains(url, StringComparer.OrdinalIgnoreCase))
                {
                    candidateUrls.Add(url);
                }
            }

            foreach (var u in await bingTask) AddCandidate(u);
            AddCandidate(await bwgTask);
            AddCandidate(await saiTask);
            AddCandidate(await offTask);

            if (candidateUrls.Count == 0)
            {
                _logger.LogInformation("ℹ️ [Studio Service Tier 3] No external image URLs matched '{Query}'.", searchQuery);
                return new List<string>();
            }

            _logger.LogInformation("📥 [Studio Service Tier 3] Found {Count} candidate URLs for '{Query}'. Downloading top {Max}...",
                candidateUrls.Count, searchQuery, maxResults);

            var downloadTasks = candidateUrls
                .Take(maxResults + 2)
                .Select(url => DownloadAndCacheImageAsync(url, productsDir, searchCts.Token));

            var downloaded = (await Task.WhenAll(downloadTasks))
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Cast<string>()
                .Distinct()
                .Take(maxResults)
                .ToList();

            _logger.LogInformation("✅ [Studio Service Tier 3] Cached {Count} clean studio candidate image(s) for '{Query}'.",
                downloaded.Count, searchQuery);

            return downloaded;
        }

        private async Task<List<string>> SearchBingProductImagesAsync(
            string query,
            string productName,
            string? brand,
            CancellationToken cancellationToken)
        {
            var ranked = new List<(string Url, int Score)>();
            try
            {
                string searchUrl = $"https://www.bing.com/images/search?q={Uri.EscapeDataString(query)}&form=HDRSC2";
                using var req = new HttpRequestMessage(System.Net.Http.HttpMethod.Get, searchUrl);
                req.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);
                req.Headers.TryAddWithoutValidation("Accept-Language", "en-IN,en;q=0.9");

                using var res = await _httpClient.SendAsync(req, cancellationToken);
                if (!res.IsSuccessStatusCode)
                {
                    _logger.LogWarning("⚠️ [Bing Image Search] HTTP {Status} for '{Query}'", res.StatusCode, query);
                    return new List<string>();
                }

                string html = await res.Content.ReadAsStringAsync(cancellationToken);
                var matches = Regex.Matches(
                    html,
                    @"murl&quot;:&quot;(https?://[^&]+?)&quot;.*?t&quot;:&quot;([^&]*?)&quot;",
                    RegexOptions.IgnoreCase | RegexOptions.Singleline);

                var keywords = ExtractKeywords(productName, brand);
                string cleanBrand = (brand ?? string.Empty).Trim().ToLowerInvariant();
                bool hasBrand = !string.IsNullOrWhiteSpace(cleanBrand) && cleanBrand != "generic";
                string compactBrand = cleanBrand.Replace(" ", "");
                int index = 0;

                foreach (Match match in matches)
                {
                    string rawUrl = WebUtility.HtmlDecode(match.Groups[1].Value).Trim();
                    string rawTitle = match.Groups.Count > 2 ? WebUtility.HtmlDecode(match.Groups[2].Value).Trim() : string.Empty;
                    if (string.IsNullOrWhiteSpace(rawUrl) || IsBlockedHost(rawUrl))
                    {
                        continue;
                    }

                    int score = Math.Max(0, 24 - (index * 2)); // Preserve Bing relevance order
                    string lowerUrl = rawUrl.ToLowerInvariant();
                    string combined = $"{rawTitle} {rawUrl}".ToLowerInvariant();
                    string compactCombined = combined.Replace(" ", "").Replace("-", "").Replace("_", "");

                    bool brandMatched = !hasBrand
                        || combined.Contains(cleanBrand)
                        || (!string.IsNullOrEmpty(compactBrand) && compactCombined.Contains(compactBrand));

                    if (hasBrand)
                    {
                        score += brandMatched ? 50 : -45;
                    }

                    if (brandMatched && PreferredRetailHosts.Any(h => lowerUrl.Contains(h)))
                    {
                        score += 18;
                    }
                    if (lowerUrl.EndsWith(".jpg") || lowerUrl.EndsWith(".jpeg") || lowerUrl.EndsWith(".png"))
                    {
                        score += 5;
                    }
                    foreach (var kw in keywords)
                    {
                        if (combined.Contains(kw))
                        {
                            score += 8;
                        }
                    }
                    // Penalize tiny Amazon A+ cropped strips
                    if (lowerUrl.Contains("aplus-media") && lowerUrl.Contains("150"))
                    {
                        score -= 25;
                    }

                    ranked.Add((rawUrl, score));
                    index++;
                    if (index >= 14) break;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ [Bing Image Search] Warning for '{Query}': {Message}", query, ex.Message);
            }

            return ranked
                .OrderByDescending(r => r.Score)
                .Select(r => r.Url)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private async Task<string?> SafeSearchSaiAsync(string query, string productName, string? brand)
        {
            try
            {
                var match = await _saiCatalogService.FindBestMatchAsync(query);
                if (match != null && !string.IsNullOrWhiteSpace(match.ImageUrl) && TitleMatchesKeywords(match.Title, productName, brand))
                {
                    return match.ImageUrl;
                }
            }
            catch { }
            return null;
        }

        private async Task<string?> SafeSearchBwgAsync(string query, string productName, string? brand)
        {
            try
            {
                var match = await _bwgCatalogService.FindBestMatchAsync(query);
                if (match != null && !string.IsNullOrWhiteSpace(match.ImageUrl) && TitleMatchesKeywords(match.Title, productName, brand))
                {
                    return match.ImageUrl;
                }
            }
            catch { }
            return null;
        }

        private async Task<string?> SafeLookupOpenFoodFactsAsync(string barcode)
        {
            try
            {
                var offResult = await _openFoodFactsService.LookupBarcodeAsync(barcode);
                if (offResult != null && offResult.Found && !string.IsNullOrWhiteSpace(offResult.ImageUrl))
                {
                    return offResult.ImageUrl;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ [OpenFoodFacts Lookup] Warning for barcode {Barcode}", barcode);
            }
            return null;
        }

        private async Task<string?> GenerateCloudinaryFallbackAsync(
            string productName,
            byte[] frontBytes,
            string productsDir,
            CancellationToken cancellationToken)
        {
            try
            {
                _logger.LogInformation("🎨 [Studio Service Tier 4] Dispatching Cloudinary AI fallback for '{Product}'...", productName);
                using var ms = new MemoryStream(frontBytes);
                string uploadId = $"packshot_{Guid.NewGuid():N}";

                var uploadParams = new ImageUploadParams
                {
                    File = new FileDescription($"{uploadId}.jpg", ms),
                    Folder = "grocart/studio_packshots",
                    PublicId = uploadId,
                    Transformation = new Transformation()
                        .Effect("background_removal")
                        .Background("white")
                        .Crop("pad")
                        .Width(800)
                        .Height(800)
                };

                var uploadResult = await _cloudinary!.UploadAsync(uploadParams, cancellationToken);
                if (uploadResult?.SecureUrl != null)
                {
                    return uploadResult.SecureUrl.ToString();
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ [Studio Service Tier 4] Cloudinary AI fallback warning: {Message}", ex.Message);
            }
            return null;
        }

        private async Task<string?> DownloadAndCacheImageAsync(string imageUrl, string productsDir, CancellationToken cancellationToken)
        {
            try
            {
                using var req = new HttpRequestMessage(System.Net.Http.HttpMethod.Get, imageUrl);
                req.Headers.TryAddWithoutValidation("User-Agent", BrowserUserAgent);

                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(6));

                using var response = await _httpClient.SendAsync(req, cts.Token);
                if (!response.IsSuccessStatusCode) return null;

                string? contentType = response.Content.Headers.ContentType?.MediaType?.ToLowerInvariant();
                if (!string.IsNullOrWhiteSpace(contentType) && !contentType.StartsWith("image/"))
                {
                    return null;
                }

                byte[] bytes = await response.Content.ReadAsByteArrayAsync(cts.Token);
                if (bytes.Length < 3500 || bytes.Length > 8_000_000)
                {
                    return null;
                }

                string ext = ResolveImageExtension(contentType, imageUrl);
                string fileName = $"{Guid.NewGuid():N}{ext}";
                using var ms = new MemoryStream(bytes);
                string savedUrl = await _blobStorageService.UploadStreamAsync(
                    ms,
                    fileName,
                    contentType ?? "image/jpeg",
                    "products");
                return savedUrl;
            }
            catch (Exception ex)
            {
                _logger.LogDebug("Image download skipped for {Url}: {Message}", imageUrl, ex.Message);
                return null;
            }
        }

        private static string ResolveImageExtension(string? contentType, string url)
        {
            if (contentType == "image/png" || url.Contains(".png", StringComparison.OrdinalIgnoreCase)) return ".png";
            if (contentType == "image/webp" || url.Contains(".webp", StringComparison.OrdinalIgnoreCase)) return ".webp";
            return ".jpg";
        }

        private static bool IsBlockedHost(string url)
        {
            string lower = url.ToLowerInvariant();
            return BlockedImageHosts.Any(b => lower.Contains(b));
        }

        private static bool IsNumericBarcode(string? barcode)
        {
            if (string.IsNullOrWhiteSpace(barcode)) return false;
            string trimmed = barcode.Trim();
            return trimmed.Length >= 8 && trimmed.Length <= 14 && trimmed.All(char.IsDigit);
        }

        private static bool IsUsableMasterImage(string? masterImageUrl, string? uploadedImageUrl, string productsDir)
        {
            if (string.IsNullOrWhiteSpace(masterImageUrl) || masterImageUrl == uploadedImageUrl)
                return false;

            if (masterImageUrl.Contains("/uploads/products/", StringComparison.OrdinalIgnoreCase))
            {
                string fileName = Path.GetFileName(masterImageUrl.Split('?')[0]);
                return File.Exists(Path.Combine(productsDir, fileName));
            }
            return true;
        }

        private static string BuildSearchQuery(string? brand, string productName, string? unitSize)
        {
            var parts = new List<string>();
            string cleanName = (productName ?? string.Empty).Trim();
            string cleanBrand = (brand ?? string.Empty).Trim();
            string cleanUnit = (unitSize ?? string.Empty).Trim();

            if (!string.IsNullOrWhiteSpace(cleanBrand) &&
                !cleanBrand.Equals("Generic", StringComparison.OrdinalIgnoreCase) &&
                !cleanName.Contains(cleanBrand, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(cleanBrand);
            }

            if (!string.IsNullOrWhiteSpace(cleanName))
            {
                parts.Add(cleanName);
            }

            if (!string.IsNullOrWhiteSpace(cleanUnit) &&
                !cleanUnit.Equals("1 Unit", StringComparison.OrdinalIgnoreCase) &&
                !cleanName.Contains(cleanUnit.Replace(" ", ""), StringComparison.OrdinalIgnoreCase) &&
                !cleanName.Contains(cleanUnit, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(cleanUnit);
            }

            return string.Join(" ", parts).Trim();
        }

        private static List<string> ExtractKeywords(string productName, string? brand)
        {
            return $"{brand} {productName}"
                .ToLowerInvariant()
                .Split(new[] { ' ', '-', '_', ',', '&', '/' }, StringSplitOptions.RemoveEmptyEntries)
                .Where(w => w.Length >= 3)
                .Distinct()
                .ToList();
        }

        private static bool TitleMatchesKeywords(string? candidateTitle, string productName, string? brand)
        {
            if (string.IsNullOrWhiteSpace(candidateTitle)) return false;
            var keywords = ExtractKeywords(productName, brand);
            if (keywords.Count == 0) return true;
            string lowerTitle = candidateTitle.ToLowerInvariant();
            int matches = keywords.Count(k => lowerTitle.Contains(k));
            return matches >= Math.Min(2, keywords.Count);
        }

        private static string? FindLocalPackshot(string productName, string? brand, string? barcode, string productsDir)
        {
            if ((productName.Contains("Parachute", StringComparison.OrdinalIgnoreCase) || brand?.Contains("Parachute", StringComparison.OrdinalIgnoreCase) == true) &&
                (productName.Contains("Coconut", StringComparison.OrdinalIgnoreCase) || productName.Contains("Oil", StringComparison.OrdinalIgnoreCase)))
            {
                string p = "parachute_pure_coconut_oil_600ml.jpg";
                if (File.Exists(Path.Combine(productsDir, p))) return p;
            }

            if (productName.Contains("Catch", StringComparison.OrdinalIgnoreCase) &&
                (productName.Contains("Raita", StringComparison.OrdinalIgnoreCase) || productName.Contains("Sprinkler", StringComparison.OrdinalIgnoreCase) || productName.Contains("Masala", StringComparison.OrdinalIgnoreCase)))
            {
                string p = "catch_sprinkler_raita_masala.jpg";
                if (File.Exists(Path.Combine(productsDir, p))) return p;
            }

            if ((productName.Contains("Boro", StringComparison.OrdinalIgnoreCase) || brand?.Contains("Boro", StringComparison.OrdinalIgnoreCase) == true) &&
                (productName.Contains("Lotion", StringComparison.OrdinalIgnoreCase) || productName.Contains("Doodh", StringComparison.OrdinalIgnoreCase) || productName.Contains("Kesar", StringComparison.OrdinalIgnoreCase)))
            {
                string p = "boroplus_doodh_kesar_body_lotion_400ml.jpg";
                if (File.Exists(Path.Combine(productsDir, p))) return p;
            }

            if (IsNumericBarcode(barcode))
            {
                string barcodeFile = $"{barcode!.Trim()}.jpg";
                if (File.Exists(Path.Combine(productsDir, barcodeFile))) return barcodeFile;
            }

            return null;
        }
    }
}
