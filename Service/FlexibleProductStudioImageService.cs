using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using GroCartAPI.Database;
using GroCartAPI.Helper;
using GroCartAPI.IService;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    /// <summary>
    /// Cloud-reliable studio product image resolver implementing IProductStudioImageService.
    /// Uses Serper Google Images (gl=in) when configured, OpenFoodFacts, Indian grocery catalogs,
    /// and strict token-relevance filtering so cloud datacenter scrapes never return random unrelated images.
    /// </summary>
    public sealed class FlexibleProductStudioImageService : IProductStudioImageService
    {
        private static readonly HashSet<string> StopWords = new(StringComparer.OrdinalIgnoreCase)
        {
            "the", "and", "for", "with", "pack", "pouch", "bottle", "jar", "box", "tin", "can",
            "bag", "sachet", "combo", "offer", "free", "extra", "new", "fresh", "pure", "natural",
            "premium", "classic", "original", "india", "indian", "product", "packshot", "image",
            "photo", "buy", "online", "price", "mrp", "gm", "gms", "gram", "grams", "kg", "kgs",
            "ml", "ltr", "liter", "liters", "litre", "pcs", "piece", "pieces", "unit", "units"
        };

        private static readonly string[] BlockedUrlSubstrings =
        {
            "bing.com", "bing.net", "msn.com", "microsoft.com", "gstatic.com/images?q=tbn",
            "doubleclick", "googlesyndication", "adservice", "analytics",
            "favicon", "sprite", "placeholder", "no-image", "noimage", "default-product",
            "shutterstock", "istockphoto", "alamy", "dreamstime", "123rf", "gettyimages",
            "depositphotos", "vecteezy", "freepik", "pinterest.", "facebook.com", "fbcdn.net",
            "instagram.com", "twitter.com", "x.com", "youtube.com", "tiktok.com",
            "captcha", "cloudflare", "challenge", ".svg", "data:image/"
        };

        private static readonly string[] PreferredIndianRetailDomains =
        {
            "bigbasket.com", "bbassets.com", "jiomart.com", "blinkit.com", "grofers.com",
            "zeptonow.com", "dmart.in", "amazon.in", "media-amazon.com", "flipkart.com",
            "rukminim", "nykaa.com", "1mg.com", "apollopharmacy.in", "pharmeasy.in",
            "netmeds.com", "swiggy.com", "instamart", "saisupermarket.in", "bwg.co.in",
            "openfoodfacts.org", "cloudinary.com"
        };

        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ApplicationDbContext _db;
        private readonly IBlobStorageService _blobStorageService;
        private readonly IOpenFoodFactsService _openFoodFactsService;
        private readonly ISaiSupermarketCatalogService _saiCatalogService;
        private readonly IBwgCatalogService _bwgCatalogService;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<FlexibleProductStudioImageService> _logger;

        private sealed record ScoredCandidate(string ImageUrl, string Title, string Source, int Score);

        public FlexibleProductStudioImageService(
            HttpClient httpClient,
            IConfiguration configuration,
            ApplicationDbContext db,
            IBlobStorageService blobStorageService,
            IOpenFoodFactsService openFoodFactsService,
            ISaiSupermarketCatalogService saiCatalogService,
            IBwgCatalogService bwgCatalogService,
            IWebHostEnvironment env,
            ILogger<FlexibleProductStudioImageService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _db = db;
            _blobStorageService = blobStorageService;
            _openFoodFactsService = openFoodFactsService;
            _saiCatalogService = saiCatalogService;
            _bwgCatalogService = bwgCatalogService;
            _env = env;
            _logger = logger;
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

            return result.PrimaryImageUrl ?? uploadedImageUrl;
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
            var result = new StudioImageSearchResult
            {
                PrimaryImageUrl = uploadedImageUrl,
                Source = "Uploaded Photo"
            };

            string query = BuildCleanQuery(brand, productName, unitSize);
            var collectedUrls = new List<string>();

            // 1. Master Catalog / Existing DB check
            string? dbImage = await TryFindExistingCatalogImageAsync(barcode, brand, productName, cancellationToken);
            if (!string.IsNullOrWhiteSpace(dbImage))
            {
                collectedUrls.Add(dbImage);
                result.Source = "Master Catalog";
            }

            // 2. OpenFoodFacts check for real numeric barcodes
            if (CatalogNormalizationHelper.IsRealNumericBarcode(barcode))
            {
                try
                {
                    var offMatch = await _openFoodFactsService.LookupBarcodeAsync(barcode!);
                    if (offMatch?.Found == true && !string.IsNullOrWhiteSpace(offMatch.ImageUrl))
                    {
                        var persistedOff = await DownloadValidateAndStoreAsync(offMatch.ImageUrl, cancellationToken);
                        if (!string.IsNullOrWhiteSpace(persistedOff) && !collectedUrls.Contains(persistedOff))
                        {
                            collectedUrls.Add(persistedOff);
                            if (result.Source == "Uploaded Photo") result.Source = "OpenFoodFacts";
                        }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("⚠️ [StudioImage] OpenFoodFacts lookup notice: {Message}", ex.Message);
                }
            }

            // 3. Live verified studio search (Serper -> Indian grocery catalogs -> strict Bing fallback)
            if (!string.IsNullOrWhiteSpace(query) && collectedUrls.Count < 5)
            {
                var webImages = await SearchProductImagesInternalAsync(query, brand, maxResults: 5 - collectedUrls.Count, cancellationToken);
                foreach (var url in webImages)
                {
                    if (!collectedUrls.Contains(url, StringComparer.OrdinalIgnoreCase))
                        collectedUrls.Add(url);
                }
                if (webImages.Count > 0 && result.Source == "Uploaded Photo")
                {
                    result.Source = HasSerperKey() ? "Serper Google Images (IN)" : "Verified Web Search";
                }
            }

            if (collectedUrls.Count > 0)
            {
                result.PrimaryImageUrl = collectedUrls[0];
                result.SuggestedImageUrls = collectedUrls.Take(5).ToList();
            }
            else if (!string.IsNullOrWhiteSpace(uploadedImageUrl))
            {
                // Keep the seller's real uploaded photo safely rather than ever picking a random image.
                result.PrimaryImageUrl = uploadedImageUrl;
                result.SuggestedImageUrls = new List<string> { uploadedImageUrl };
                result.Source = "Uploaded Photo";
            }

            return result;
        }

        public async Task<List<string>> SearchProductImagesByQueryAsync(
            string query,
            int maxResults = 6,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(query)) return new List<string>();
            int clampedMax = Math.Clamp(maxResults, 1, 8);
            return await SearchProductImagesInternalAsync(query.Trim(), brandHint: null, clampedMax, cancellationToken);
        }

        private async Task<List<string>> SearchProductImagesInternalAsync(
            string query,
            string? brandHint,
            int maxResults,
            CancellationToken cancellationToken)
        {
            var queryTokens = ExtractSignificantTokens(query);
            var brandTokens = ExtractSignificantTokens(brandHint);
            var candidates = new List<ScoredCandidate>();

            // Tier A: Serper.dev Google Images JSON API (works cleanly from Render Singapore datacenter IPs)
            string? serperKey = GetSerperApiKey();
            if (!string.IsNullOrWhiteSpace(serperKey))
            {
                var serperHits = await SearchSerperImagesAsync(query, serperKey, queryTokens, brandTokens, cancellationToken);
                candidates.AddRange(serperHits);
            }

            // Tier B: Indian Grocery Catalogs (SaiSupermarket + BWG) - strictly scored against query
            if (candidates.Count < maxResults)
            {
                var catalogHits = await SearchIndianCatalogsAsync(query, queryTokens, brandTokens);
                candidates.AddRange(catalogHits);
            }

            // Tier C: Bing Image Search fallback ONLY if we still need images AND strictly relevance-checked
            if (candidates.Count < maxResults)
            {
                var bingHits = await SearchBingStrictFallbackAsync(query, queryTokens, brandTokens, cancellationToken);
                candidates.AddRange(bingHits);
            }

            var ranked = candidates
                .Where(c => c.Score >= 3)
                .OrderByDescending(c => c.Score)
                .GroupBy(c => c.ImageUrl, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .Take(maxResults * 2)
                .ToList();

            if (ranked.Count == 0)
            {
                _logger.LogInformation("ℹ️ [StudioImage] No high-confidence studio image candidates matched '{Query}'.", query);
                return new List<string>();
            }

            var savedUrls = new List<string>();
            foreach (var candidate in ranked)
            {
                if (savedUrls.Count >= maxResults) break;
                var storedUrl = await DownloadValidateAndStoreAsync(candidate.ImageUrl, cancellationToken);
                if (!string.IsNullOrWhiteSpace(storedUrl) &&
                    !savedUrls.Contains(storedUrl, StringComparer.OrdinalIgnoreCase))
                {
                    savedUrls.Add(storedUrl);
                }
            }

            return savedUrls;
        }

        private async Task<List<ScoredCandidate>> SearchSerperImagesAsync(
            string query,
            string serperKey,
            List<string> queryTokens,
            List<string> brandTokens,
            CancellationToken cancellationToken)
        {
            var results = new List<ScoredCandidate>();
            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(8));

                var payload = new
                {
                    q = $"{query} product pack",
                    gl = "in",
                    hl = "en",
                    num = 10
                };

                using var req = new HttpRequestMessage(HttpMethod.Post, "https://google.serper.dev/images");
                req.Headers.Add("X-API-KEY", serperKey);
                req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

                using var res = await _httpClient.SendAsync(req, cts.Token);
                if (!res.IsSuccessStatusCode)
                {
                    _logger.LogWarning("⚠️ [Serper] Google Images returned HTTP {Status}", (int)res.StatusCode);
                    return results;
                }

                string json = await res.Content.ReadAsStringAsync(cts.Token);
                using var doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("images", out var imagesProp) || imagesProp.ValueKind != JsonValueKind.Array)
                    return results;

                foreach (var img in imagesProp.EnumerateArray())
                {
                    string imageUrl = img.TryGetProperty("imageUrl", out var u) ? (u.GetString() ?? "") : "";
                    string title = img.TryGetProperty("title", out var t) ? (t.GetString() ?? "") : "";
                    int width = img.TryGetProperty("imageWidth", out var w) && w.TryGetInt32(out int wi) ? wi : 0;
                    int height = img.TryGetProperty("imageHeight", out var h) && h.TryGetInt32(out int hi) ? hi : 0;

                    if (width > 0 && height > 0 && (width < 150 || height < 150))
                        continue;

                    int score = ScoreCandidate(imageUrl, title, queryTokens, brandTokens, bonusFromTrustedApi: 2);
                    if (score > 0)
                    {
                        results.Add(new ScoredCandidate(imageUrl, title, "Serper", score));
                    }
                }

                _logger.LogInformation("🔍 [Serper] Scored {Count} relevant studio image candidates for '{Query}'", results.Count, query);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [Serper] Image search notice: {Message}", ex.Message);
            }

            return results;
        }

        private async Task<List<ScoredCandidate>> SearchIndianCatalogsAsync(
            string query,
            List<string> queryTokens,
            List<string> brandTokens)
        {
            var results = new List<ScoredCandidate>();

            try
            {
                var saiHits = await _saiCatalogService.SearchIndianGroceryCatalogAsync(query);
                foreach (var item in saiHits)
                {
                    if (string.IsNullOrWhiteSpace(item.ImageUrl)) continue;
                    int score = ScoreCandidate(item.ImageUrl, item.Title, queryTokens, brandTokens, bonusFromTrustedApi: 2);
                    if (score > 0) results.Add(new ScoredCandidate(item.ImageUrl, item.Title, "SaiSupermarket", score));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [StudioImage] SaiSupermarket notice: {Message}", ex.Message);
            }

            try
            {
                var bwgHits = await _bwgCatalogService.SearchIndianGroceryCatalogAsync(query);
                foreach (var item in bwgHits)
                {
                    if (string.IsNullOrWhiteSpace(item.ImageUrl)) continue;
                    int score = ScoreCandidate(item.ImageUrl, item.Title, queryTokens, brandTokens, bonusFromTrustedApi: 2);
                    if (score > 0) results.Add(new ScoredCandidate(item.ImageUrl, item.Title, "BWG", score));
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [StudioImage] BWG notice: {Message}", ex.Message);
            }

            return results;
        }

        private async Task<List<ScoredCandidate>> SearchBingStrictFallbackAsync(
            string query,
            List<string> queryTokens,
            List<string> brandTokens,
            CancellationToken cancellationToken)
        {
            var results = new List<ScoredCandidate>();
            if (queryTokens.Count == 0) return results;

            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(6));

                string searchUrl = $"https://www.bing.com/images/search?q={Uri.EscapeDataString(query + " product india")}&form=HDRSC2&mkt=en-IN&setlang=en";
                using var req = new HttpRequestMessage(HttpMethod.Get, searchUrl);
                req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/124.0.0.0 Safari/537.36");
                req.Headers.AcceptLanguage.ParseAdd("en-IN,en;q=0.9");

                using var res = await _httpClient.SendAsync(req, cts.Token);
                if (!res.IsSuccessStatusCode) return results;

                string html = await res.Content.ReadAsStringAsync(cts.Token);
                if (string.IsNullOrWhiteSpace(html) ||
                    html.Contains("captcha", StringComparison.OrdinalIgnoreCase) ||
                    html.Contains("Are you a robot", StringComparison.OrdinalIgnoreCase))
                {
                    _logger.LogWarning("⚠️ [Bing Fallback] Bot/captcha page detected on server IP; skipping Bing results.");
                    return results;
                }

                // Bing stores metadata in `m="{...&quot;murl&quot;:&quot;...&quot;,&quot;t&quot;:&quot;...&quot;...}"`
                var cardMatches = Regex.Matches(
                    html,
                    @"m=""([^""]*&quot;murl&quot;:&quot;[^""]+&quot;[^""]*)""",
                    RegexOptions.IgnoreCase);

                foreach (Match card in cardMatches)
                {
                    string decoded = WebUtility.HtmlDecode(card.Groups[1].Value);
                    try
                    {
                        using var doc = JsonDocument.Parse(decoded);
                        string murl = doc.RootElement.TryGetProperty("murl", out var mProp) ? (mProp.GetString() ?? "") : "";
                        string title = doc.RootElement.TryGetProperty("t", out var tProp) ? (tProp.GetString() ?? "") : "";

                        // Require strict token overlap on Bing so unrelated datacenter thumbnails never pass.
                        int score = ScoreCandidate(murl, title, queryTokens, brandTokens, bonusFromTrustedApi: 0);
                        if (score >= 4)
                        {
                            results.Add(new ScoredCandidate(murl, title, "Bing", score));
                        }
                    }
                    catch
                    {
                        // Ignore malformed metadata fragments.
                    }
                }

                _logger.LogInformation("🔎 [Bing Strict] Retained {Count} relevance-verified candidates for '{Query}'", results.Count, query);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [Bing Strict] Search notice: {Message}", ex.Message);
            }

            return results;
        }

        private async Task<string?> TryFindExistingCatalogImageAsync(
            string? barcode,
            string? brand,
            string productName,
            CancellationToken cancellationToken)
        {
            try
            {
                if (CatalogNormalizationHelper.IsRealNumericBarcode(barcode))
                {
                    var masterByBarcode = await _db.MasterProducts
                        .AsNoTracking()
                        .Where(m => m.Barcode == barcode && !string.IsNullOrEmpty(m.ImageUrl))
                        .Select(m => m.ImageUrl!)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (IsReachableImageUrl(masterByBarcode))
                        return masterByBarcode;
                }

                var tokens = ExtractSignificantTokens($"{brand} {productName}");
                if (tokens.Count == 0) return null;

                string primaryToken = tokens.OrderByDescending(t => t.Length).First().ToLowerInvariant();
                var candidates = await _db.MasterProducts
                    .AsNoTracking()
                    .Where(m => !string.IsNullOrEmpty(m.ImageUrl) && m.Name.ToLower().Contains(primaryToken))
                    .Select(m => new { m.Name, m.ImageUrl })
                    .Take(10)
                    .ToListAsync(cancellationToken);

                foreach (var c in candidates)
                {
                    if (!IsReachableImageUrl(c.ImageUrl)) continue;
                    int score = ScoreCandidate(c.ImageUrl!, c.Name, tokens, ExtractSignificantTokens(brand), bonusFromTrustedApi: 2);
                    if (score >= 4) return c.ImageUrl;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [StudioImage] DB lookup notice: {Message}", ex.Message);
            }

            return null;
        }

        private bool IsReachableImageUrl(string? url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            if (url.Contains("cloudinary.com", StringComparison.OrdinalIgnoreCase) ||
                url.Contains(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase))
                return true;

            if (url.Contains("/uploads/products/", StringComparison.OrdinalIgnoreCase))
            {
                string webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
                string fileName = Path.GetFileName(url.Split('?')[0]);
                return File.Exists(Path.Combine(webRoot, "uploads", "products", fileName));
            }

            return Uri.IsWellFormedUriString(url, UriKind.Absolute) && !IsBlockedUrl(url);
        }

        private async Task<string?> DownloadValidateAndStoreAsync(string imageUrl, CancellationToken cancellationToken)
        {
            if (string.IsNullOrWhiteSpace(imageUrl) || IsBlockedUrl(imageUrl))
                return null;

            if (imageUrl.Contains("cloudinary.com", StringComparison.OrdinalIgnoreCase) ||
                imageUrl.Contains(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase))
                return imageUrl;

            try
            {
                using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                cts.CancelAfter(TimeSpan.FromSeconds(7));

                using var req = new HttpRequestMessage(HttpMethod.Get, imageUrl);
                req.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36");

                using var res = await _httpClient.SendAsync(req, cts.Token);
                if (!res.IsSuccessStatusCode) return null;

                string contentType = res.Content.Headers.ContentType?.MediaType ?? string.Empty;
                if (!contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
                    contentType.Contains("svg", StringComparison.OrdinalIgnoreCase))
                    return null;

                byte[] bytes = await res.Content.ReadAsByteArrayAsync(cts.Token);
                if (bytes.Length < 2500 || bytes.Length > 10 * 1024 * 1024)
                    return null;

                string ext = contentType.Contains("png", StringComparison.OrdinalIgnoreCase) ? ".png"
                    : contentType.Contains("webp", StringComparison.OrdinalIgnoreCase) ? ".webp"
                    : ".jpg";

                using var ms = new MemoryStream(bytes);
                return await _blobStorageService.UploadStreamAsync(ms, $"{Guid.NewGuid():N}{ext}", contentType, "products");
            }
            catch
            {
                return null;
            }
        }

        private static int ScoreCandidate(
            string imageUrl,
            string title,
            List<string> queryTokens,
            List<string> brandTokens,
            int bonusFromTrustedApi)
        {
            if (string.IsNullOrWhiteSpace(imageUrl) || !Uri.IsWellFormedUriString(imageUrl, UriKind.Absolute))
                return 0;

            if (IsBlockedUrl(imageUrl))
                return 0;

            string haystack = $"{title} {Uri.UnescapeDataString(imageUrl)}".ToLowerInvariant();

            int matchedTokens = 0;
            foreach (var token in queryTokens)
            {
                if (haystack.Contains(token, StringComparison.Ordinal))
                    matchedTokens++;
            }

            bool brandMatched = brandTokens.Count == 0 ||
                                brandTokens.Any(b => haystack.Contains(b, StringComparison.Ordinal));

            int requiredMatches = queryTokens.Count switch
            {
                <= 1 => 1,
                2 => 1,
                _ => 2
            };

            // For non-API scraped sources (bonus == 0), enforce brand match when brand is known + strict token overlap.
            if (bonusFromTrustedApi == 0 && (!brandMatched || matchedTokens < requiredMatches))
                return 0;

            if (matchedTokens == 0)
                return 0;

            int score = (matchedTokens * 2) + bonusFromTrustedApi;
            if (brandMatched && brandTokens.Count > 0) score += 2;
            if (PreferredIndianRetailDomains.Any(d => imageUrl.Contains(d, StringComparison.OrdinalIgnoreCase)))
                score += 3;

            return score;
        }

        private static bool IsBlockedUrl(string url)
        {
            return BlockedUrlSubstrings.Any(b => url.Contains(b, StringComparison.OrdinalIgnoreCase));
        }

        private static string BuildCleanQuery(string? brand, string productName, string? unitSize)
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(brand) &&
                !brand.Equals("Generic", StringComparison.OrdinalIgnoreCase) &&
                !productName.Contains(brand, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(brand.Trim());
            }

            if (!string.IsNullOrWhiteSpace(productName))
                parts.Add(productName.Trim());

            if (!string.IsNullOrWhiteSpace(unitSize) &&
                !unitSize.Equals("1 Unit", StringComparison.OrdinalIgnoreCase) &&
                !productName.Contains(unitSize, StringComparison.OrdinalIgnoreCase))
            {
                parts.Add(unitSize.Trim());
            }

            return Regex.Replace(string.Join(" ", parts), @"\s+", " ").Trim();
        }

        private static List<string> ExtractSignificantTokens(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return new List<string>();

            return Regex.Matches(input.ToLowerInvariant(), @"[a-z0-9]+")
                .Select(m => m.Value)
                .Where(t => t.Length >= 3 && !StopWords.Contains(t) && !t.All(char.IsDigit))
                .Distinct(StringComparer.Ordinal)
                .ToList();
        }

        private bool HasSerperKey() => !string.IsNullOrWhiteSpace(GetSerperApiKey());

        private string? GetSerperApiKey()
        {
            var candidates = new[]
            {
                _configuration["ImageSearch:SerperApiKey"],
                _configuration["Serper:ApiKey"],
                Environment.GetEnvironmentVariable("ImageSearch__SerperApiKey"),
                Environment.GetEnvironmentVariable("Serper__ApiKey"),
                Environment.GetEnvironmentVariable("SERPER_API_KEY")
            };

            foreach (var raw in candidates)
            {
                if (string.IsNullOrWhiteSpace(raw)) continue;
                string trimmed = raw.Trim();
                if (trimmed.StartsWith("<", StringComparison.Ordinal) ||
                    trimmed.StartsWith("YOUR_", StringComparison.OrdinalIgnoreCase))
                    continue;
                return trimmed;
            }
            return null;
        }
    }
}
