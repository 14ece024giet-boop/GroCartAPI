using System.Text.Json;
using System.Text.Json.Serialization;
using GroCartAPI.Database;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public interface IOpenFoodFactsService
    {
        Task<BarcodeProductResultDto?> LookupBarcodeAsync(string barcode);
    }

    public class BarcodeProductResultDto
    {
        public bool Found { get; set; }
        public string Source { get; set; } = "OpenFoodFacts";
        public string Barcode { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string BrandName { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public string UnitSize { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public decimal SuggestedMrp { get; set; }
        public string Description { get; set; } = string.Empty;
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
    }

    public class OpenFoodFactsService : IOpenFoodFactsService
    {
        private readonly HttpClient _httpClient;
        private readonly ApplicationDbContext _dbContext;
        private readonly ILogger<OpenFoodFactsService> _logger;

        public OpenFoodFactsService(HttpClient httpClient, ApplicationDbContext dbContext, ILogger<OpenFoodFactsService> logger)
        {
            _httpClient = httpClient;
            _dbContext = dbContext;
            _logger = logger;
            _httpClient.DefaultRequestHeaders.UserAgent.ParseAdd("GroCartApp/1.0 (contact@grocart.com)");
        }

        public async Task<BarcodeProductResultDto?> LookupBarcodeAsync(string barcode)
        {
            if (string.IsNullOrWhiteSpace(barcode)) return null;
            barcode = barcode.Trim();

            try
            {
                string url = $"https://in.openfoodfacts.org/api/v2/product/{barcode}.json";
                var response = await _httpClient.GetAsync(url);

                if (!response.IsSuccessStatusCode)
                {
                    url = $"https://world.openfoodfacts.org/api/v2/product/{barcode}.json";
                    response = await _httpClient.GetAsync(url);
                }

                if (response.IsSuccessStatusCode)
                {
                    var json = await response.Content.ReadAsStringAsync();
                    using var doc = JsonDocument.Parse(json);
                    var root = doc.RootElement;

                    if (root.TryGetProperty("status", out var statusProp) && statusProp.GetInt32() == 1)
                    {
                        if (root.TryGetProperty("product", out var productElem))
                        {
                            string name = GetStringProperty(productElem, "product_name_en") ??
                                          GetStringProperty(productElem, "product_name") ??
                                          "New Product";

                            string brand = GetStringProperty(productElem, "brands")?.Split(',').FirstOrDefault()?.Trim() ?? "Generic";
                            string quantity = GetStringProperty(productElem, "quantity") ??
                                              GetStringProperty(productElem, "serving_size") ?? "1 Unit";

                            string imageUrl = GetStringProperty(productElem, "image_front_url") ??
                                              GetStringProperty(productElem, "image_url") ??
                                              GetStringProperty(productElem, "image_small_url") ?? "";

                            string categories = GetStringProperty(productElem, "categories") ?? "General Grocery";
                            string primaryCat = categories.Split(',').FirstOrDefault()?.Trim() ?? "Groceries";

                            string? expiryDate = GetStringProperty(productElem, "expiration_date") ??
                                                 GetStringProperty(productElem, "conservation_conditions");

                            return new BarcodeProductResultDto
                            {
                                Found = true,
                                Source = "OpenFoodFacts",
                                Barcode = barcode,
                                Name = name,
                                BrandName = brand,
                                CategoryName = primaryCat,
                                UnitSize = quantity,
                                ImageUrl = imageUrl,
                                SuggestedMrp = 0,
                                Description = $"{name} by {brand}. Fresh packaging.",
                                ExpiryDate = expiryDate
                            };
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to query Open Food Facts for barcode {Barcode}", barcode);
            }

            return new BarcodeProductResultDto
            {
                Found = false,
                Barcode = barcode,
                Name = "",
                BrandName = "",
                ImageUrl = "",
                UnitSize = "1 Unit"
            };
        }

        private static string? GetStringProperty(JsonElement element, string propName)
        {
            if (element.TryGetProperty(propName, out var prop) && prop.ValueKind == JsonValueKind.String)
            {
                var val = prop.GetString();
                return string.IsNullOrWhiteSpace(val) ? null : val.Trim();
            }
            return null;
        }
    }
}
