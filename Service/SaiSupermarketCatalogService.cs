using System.Net;
using System.Text.RegularExpressions;

namespace GroCartAPI.Service
{
    public interface ISaiSupermarketCatalogService
    {
        Task<List<AiProductScanResultDto>> SearchIndianGroceryCatalogAsync(string queryOrBarcode);
        Task<AiProductScanResultDto?> FindBestMatchAsync(string queryOrBarcode);
    }

    public class SaiSupermarketCatalogService : ISaiSupermarketCatalogService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<SaiSupermarketCatalogService> _logger;
        private const string BaseUrl = "https://saisupermarket.in";
        private const string SearchEndpoint = "https://saisupermarket.in/product-list.php";

        public SaiSupermarketCatalogService(HttpClient httpClient, ILogger<SaiSupermarketCatalogService> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        }

        public async Task<List<AiProductScanResultDto>> SearchIndianGroceryCatalogAsync(string queryOrBarcode)
        {
            var results = new List<AiProductScanResultDto>();
            if (string.IsNullOrWhiteSpace(queryOrBarcode)) return results;

            string cleanQuery = queryOrBarcode.Trim();
            _logger.LogInformation("🛒 [SaiSupermarket] Searching Indian supermarket catalog for '{Query}'...", cleanQuery);

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                var formContent = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("search", cleanQuery)
                });

                var response = await _httpClient.PostAsync(SearchEndpoint, formContent, cts.Token);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("⚠️ [SaiSupermarket] HTTP returned status {Status}", response.StatusCode);
                    return results;
                }

                string html = await response.Content.ReadAsStringAsync(cts.Token);
                if (string.IsNullOrWhiteSpace(html)) return results;

                // Match product cards from HTML
                // Pattern for product image and title:
                // <img src="(?:\.\./)?(product/\d+\.(?:jpg|jpeg|png))"[^>]*alt="([^"]+)"
                var imgMatches = Regex.Matches(html, @"<img\s+[^>]*src=[""'](?:\.\./)?(product/\d+\.(?:jpg|jpeg|png))[""'][^>]*alt=[""']([^""']+)[""']", RegexOptions.IgnoreCase);

                // Fallback if alt is before src or vice versa
                if (imgMatches.Count == 0)
                {
                    imgMatches = Regex.Matches(html, @"<img\s+[^>]*alt=[""']([^""']+)[""'][^>]*src=[""'](?:\.\./)?(product/\d+\.(?:jpg|jpeg|png))[""']", RegexOptions.IgnoreCase);
                }

                // Match prices: Rate : <span class='item_price'>(\d+(?:\.\d+)?)</span> MRP :<del>(\d+(?:\.\d+)?)</del>
                var priceMatches = Regex.Matches(html, @"Rate\s*:\s*<span[^>]*class=['""]item_price['""][^>]*>([\d\.]+)</span>\s*MRP\s*:\s*<del>([\d\.]+)</del>", RegexOptions.IgnoreCase);

                // Match EAN barcodes: EAN:(\d+)
                var eanMatches = Regex.Matches(html, @"EAN\s*:\s*(\d+)", RegexOptions.IgnoreCase);

                for (int i = 0; i < imgMatches.Count; i++)
                {
                    var m = imgMatches[i];
                    string imgPath = m.Groups[1].Value.StartsWith("product/") ? m.Groups[1].Value : m.Groups[2].Value;
                    string rawTitle = m.Groups[1].Value.StartsWith("product/") ? m.Groups[2].Value : m.Groups[1].Value;

                    string decodedTitle = WebUtility.HtmlDecode(rawTitle).Trim();
                    if (string.IsNullOrWhiteSpace(decodedTitle)) continue;

                    string fullImageUrl = $"{BaseUrl}/{imgPath.TrimStart('/')}";

                    decimal sellingPrice = 0;
                    decimal mrp = 0;
                    if (i < priceMatches.Count)
                    {
                        decimal.TryParse(priceMatches[i].Groups[1].Value, out sellingPrice);
                        decimal.TryParse(priceMatches[i].Groups[2].Value, out mrp);
                    }

                    if (mrp == 0 && sellingPrice > 0) mrp = sellingPrice;

                    string ean = "";
                    if (i < eanMatches.Count)
                    {
                        ean = eanMatches[i].Groups[1].Value.Trim();
                    }

                    string unitSize = ExtractUnitSize(decodedTitle);
                    string brand = ExtractBrand(decodedTitle);
                    string category = DetermineCategory(decodedTitle);

                    results.Add(new AiProductScanResultDto
                    {
                        Success = true,
                        Title = decodedTitle,
                        Brand = brand,
                        UnitSize = unitSize,
                        EstimatedMrp = mrp > 0 ? mrp : sellingPrice,
                        Category = category,
                        ImageUrl = fullImageUrl,
                        Description = $"{decodedTitle} - Authentic Indian Supermarket FMCG item."
                    });
                }

                _logger.LogInformation("✅ [SaiSupermarket] Successfully matched {Count} products for '{Query}'", results.Count, cleanQuery);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "⚠️ [SaiSupermarket] Error querying catalog for '{Query}': {Message}", cleanQuery, ex.Message);
            }

            return results;
        }

        public async Task<AiProductScanResultDto?> FindBestMatchAsync(string queryOrBarcode)
        {
            var list = await SearchIndianGroceryCatalogAsync(queryOrBarcode);
            return list.FirstOrDefault();
        }

        private static string ExtractUnitSize(string name)
        {
            var match = Regex.Match(name, @"(\d+(\.\d+)?\s*(gm|g|kg|ml|l|ltr|litre|pieces|pcs|pack|sachets|tablets))", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Value.Trim().ToUpper();
            }
            return "1 Unit";
        }

        private static string ExtractBrand(string name)
        {
            string[] knownBrands = {
                "Maggi", "Nestle", "Cadbury", "Haldiram", "Britannia", "Parle", "Sunfeast",
                "Tata", "Aashirvaad", "Fortune", "Amul", "Mother Dairy", "Dabur", "Patanjali",
                "Saffola", "Emami", "Dettol", "Surf Excel", "Ariel", "Vim", "Colgate",
                "Pepsodent", "Sensodyne", "Head & Shoulders", "Dove", "Pantene", "Lux",
                "Lifebuoy", "Lipton", "Taj Mahal", "Red Label", "Tata Tea", "Bru", "Nescafe",
                "Kissan", "Tops", "Ching's", "Everest", "MDH", "Catch", "MTR", "Real", "Tropicana"
            };

            foreach (var b in knownBrands)
            {
                if (name.StartsWith(b, StringComparison.OrdinalIgnoreCase) || name.Contains(b, StringComparison.OrdinalIgnoreCase))
                {
                    return b;
                }
            }

            var parts = name.Split(new[] { ' ', '-', '–', '|' }, StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[0] : "Generic";
        }

        private static string DetermineCategory(string name)
        {
            string lower = name.ToLowerInvariant();
            if (lower.Contains("muesli") || lower.Contains("oats") || lower.Contains("corn flakes") || lower.Contains("milk") || lower.Contains("butter") || lower.Contains("paneer") || lower.Contains("cheese") || lower.Contains("ghee"))
                return "Dairy & Breakfast";
            if (lower.Contains("atta") || lower.Contains("rice") || lower.Contains("dal") || lower.Contains("oil") || lower.Contains("sugar") || lower.Contains("salt") || lower.Contains("wheat") || lower.Contains("besan") || lower.Contains("maida"))
                return "Atta, Rice & Staples";
            if (lower.Contains("sauce") || lower.Contains("ketchup") || lower.Contains("noodles") || lower.Contains("pasta") || lower.Contains("soup") || lower.Contains("ready to eat") || lower.Contains("instant"))
                return "Instant Foods";
            if (lower.Contains("chips") || lower.Contains("namkeen") || lower.Contains("bhujia") || lower.Contains("biscuit") || lower.Contains("cookie") || lower.Contains("rusk") || lower.Contains("chocolate"))
                return "Snacks & Munchies";
            if (lower.Contains("tea") || lower.Contains("coffee") || lower.Contains("juice") || lower.Contains("cola") || lower.Contains("drink") || lower.Contains("squash") || lower.Contains("syrup"))
                return "Beverages";
            if (lower.Contains("soap") || lower.Contains("shampoo") || lower.Contains("toothpaste") || lower.Contains("face wash") || lower.Contains("creme") || lower.Contains("lotion"))
                return "Personal Care";

            return "General Grocery";
        }
    }
}

