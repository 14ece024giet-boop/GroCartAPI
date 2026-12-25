using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace GroCartAPI.Service
{
    public interface IBwgCatalogService
    {
        Task<List<AiProductScanResultDto>> SearchIndianGroceryCatalogAsync(string query);
        Task<AiProductScanResultDto?> FindBestMatchAsync(string query);
    }

    public class BwgCatalogService : IBwgCatalogService
    {
        private readonly HttpClient _httpClient;
        private readonly ILogger<BwgCatalogService> _logger;

        public BwgCatalogService(HttpClient httpClient, ILogger<BwgCatalogService> logger)
        {
            _httpClient = httpClient;
            _logger = logger;
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120.0.0.0 Safari/537.36");
        }

        public async Task<List<AiProductScanResultDto>> SearchIndianGroceryCatalogAsync(string query)
        {
            var results = new List<AiProductScanResultDto>();
            if (string.IsNullOrWhiteSpace(query)) return results;

            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(1500));
                string cleanQuery = Uri.EscapeDataString(query.Trim());
                string url = $"https://bwg.co.in/wp-json/wc/store/v1/products?search={cleanQuery}&per_page=8";

                var response = await _httpClient.GetAsync(url, cts.Token);
                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    if (root.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in root.EnumerateArray())
                        {
                            string rawName = item.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? "" : "";
                            string decodedName = WebUtility.HtmlDecode(rawName).Trim();

                            if (string.IsNullOrWhiteSpace(decodedName)) continue;

                            // Extract pricing (Prices are in minor units, e.g., 28500 = 285.00)
                            decimal mrp = 0;
                            decimal sellingPrice = 0;
                            if (item.TryGetProperty("prices", out var pricesElem))
                            {
                                if (pricesElem.TryGetProperty("regular_price", out var regProp) && decimal.TryParse(regProp.GetString(), out var regVal))
                                {
                                    mrp = regVal / 100m;
                                }
                                if (pricesElem.TryGetProperty("price", out var priceProp) && decimal.TryParse(priceProp.GetString(), out var pVal))
                                {
                                    sellingPrice = pVal / 100m;
                                }
                            }

                            if (mrp == 0 && sellingPrice > 0) mrp = sellingPrice;

                            // Extract HD Image
                            string imageUrl = "";
                            if (item.TryGetProperty("images", out var imagesElem) && imagesElem.ValueKind == JsonValueKind.Array && imagesElem.GetArrayLength() > 0)
                            {
                                var firstImg = imagesElem[0];
                                if (firstImg.TryGetProperty("src", out var srcProp))
                                {
                                    imageUrl = srcProp.GetString() ?? "";
                                }
                            }

                            // Extract Unit Size from Name (e.g. 450gm, 1kg, 500g, 1L, 200ml)
                            string unitSize = ExtractUnitSize(decodedName);
                            string brand = ExtractBrand(decodedName);
                            string category = DetermineCategory(decodedName);

                            results.Add(new AiProductScanResultDto
                            {
                                Success = true,
                                Title = decodedName,
                                Brand = brand,
                                UnitSize = unitSize,
                                EstimatedMrp = mrp > 0 ? mrp : sellingPrice,
                                Category = category,
                                ImageUrl = imageUrl,
                                Description = $"{decodedName} - Authentic Indian FMCG pack."
                            });
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to query BWG Indian catalog for '{Query}'", query);
            }

            return results;
        }

        public async Task<AiProductScanResultDto?> FindBestMatchAsync(string query)
        {
            var list = await SearchIndianGroceryCatalogAsync(query);
            return list.FirstOrDefault();
        }

        private static string ExtractUnitSize(string name)
        {
            var match = Regex.Match(name, @"(\d+(\.\d+)?\s*(gm|g|kg|ml|l|ltr|litre|pieces|pcs|pack|sachets|tablets))", RegexOptions.IgnoreCase);
            if (match.Success)
            {
                return match.Value.Trim();
            }
            return "1 Unit";
        }

        private static string ExtractBrand(string name)
        {
            string[] knownBrands = {
                "Yoga Bar", "Yogabar", "Tata", "Aashirvaad", "Fortune", "Amul", "Mother Dairy",
                "Maggi", "Nestle", "Cadbury", "Haldiram", "Britannia", "Parle", "Sunfeast",
                "Dabur", "Patanjali", "Saffola", "Emami", "Dettol", "Surf Excel", "Ariel", "Vim"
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
            if (lower.Contains("noodles") || lower.Contains("pasta") || lower.Contains("soup") || lower.Contains("ready to eat") || lower.Contains("instant"))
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