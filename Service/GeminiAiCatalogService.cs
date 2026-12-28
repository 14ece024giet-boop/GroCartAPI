using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models;
using Microsoft.EntityFrameworkCore;

namespace GroCartAPI.Service
{
    public interface IAiProductCatalogService
    {
        Task<AiProductScanResultDto> AnalyzeProductPhotoAsync(byte[] imageBytes, string mimeType);
        Task<AiProductScanResultDto> FindProductImageAndDetailsAsync(string query);
        Task<string?> FindStudioPackshotUrlAsync(string brand, string productTitle, string unitSize);
    }

    public class AiProductScanResultDto
    {
        public bool Success { get; set; }
        public string Source { get; set; } = "Bharat Wholesale (BWG)";
        public string Title { get; set; } = string.Empty;
        public string Brand { get; set; } = string.Empty;
        public string UnitSize { get; set; } = string.Empty;
        public string? PromoOffer { get; set; }
        public decimal EstimatedMrp { get; set; }
        public string Category { get; set; } = string.Empty;
        public string ImageUrl { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string? MfgDate { get; set; }
        public string? ExpiryDate { get; set; }
        public string? BatchNumber { get; set; }
        public List<string> SuggestedTags { get; set; } = new();
    }

    public class GeminiAiCatalogService : IAiProductCatalogService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<GeminiAiCatalogService> _logger;
        private readonly IBwgCatalogService _bwgCatalogService;
        private readonly IServiceProvider _serviceProvider;
        private readonly IErrorLogService _errorLogService;
        private readonly IVisionAiProviderClient _visionAiClient;

        public GeminiAiCatalogService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<GeminiAiCatalogService> logger,
            IBwgCatalogService bwgCatalogService,
            IServiceProvider serviceProvider,
            IErrorLogService errorLogService,
            IVisionAiProviderClient visionAiClient)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
            _bwgCatalogService = bwgCatalogService;
            _serviceProvider = serviceProvider;
            _errorLogService = errorLogService;
            _visionAiClient = visionAiClient;
        }

        public async Task<AiProductScanResultDto> AnalyzeProductPhotoAsync(byte[] imageBytes, string mimeType)
        {
            string prompt = @"You are a master retail OCR catalog expert specializing in Indian FMCG grocery and beverage packages.
Analyze this product packaging photo with strict precision:
1. BRAND: Identify the primary brand logo (e.g. 'Pepsi', 'Coca-Cola', 'Yoga Bar', 'Tata', 'Aashirvaad', 'Maggi', 'Nestle', 'Britannia', 'Amul', 'Fortune', 'Cadbury').
2. OFFICIAL TITLE: Extract ONLY the official product name and variant (e.g. 'Pepsi Soft Drink', 'Millet Muesli Nuts & Seeds Crunch', 'Shuddh Chakki Atta'). DO NOT include generic buzzwords (e.g., ignore '100% Refreshing', 'High Protein', 'Superfood').
3. UNIT SIZE & PROMO: 
   - Extract the exact base quantity printed (e.g. '250ml', '500g', '1L', '450g').
   - If there is a promotional free quantity (e.g., '250ml + 150ml Free' or '20% Extra' or 'Buy 1 Get 1'), format unitSize as '250ml (+150ml Free)' or '400ml Promo Pack' and set promoOffer to '150ml Free'.
4. ESTIMATED MRP: State the printed retail MRP in Indian Rupees (INR) or standard retail MRP.
5. CATEGORY: Exactly one of: Dairy & Breakfast, Atta, Rice & Staples, Snacks & Munchies, Instant Foods, Beverages, Personal Care, Household, Bakery & Biscuits.
6. MFG DATE: Extract the printed Date of Manufacturing (PKD / Mfg Date) if visible on the stamp (e.g. '10/2025' or '15-Aug-2025' or 'Aug 2025').
7. EXPIRY / USE BY / BEST BEFORE: Extract the Expiry Date, Best Before duration or Use By date if printed (e.g. '10/2026', '12 Months from PKD', 'Use by 15-Aug-2026').
8. BATCH NUMBER: Extract the printed batch number or lot number (e.g. 'B.No. A4219').

Output a strict JSON object:
{
  ""title"": ""Official Product Name (e.g. Pepsi Soft Drink)"",
  ""brand"": ""Brand Name (e.g. Pepsi)"",
  ""unitSize"": ""250ml (+150ml Free)"",
  ""promoOffer"": ""150ml Free"",
  ""estimatedMrp"": 20.00,
  ""category"": ""Beverages"",
  ""imageUrl"": """",
  ""description"": ""Chilled and refreshing packaged beverage."",
  ""mfgDate"": ""10/2025"",
  ""expiryDate"": ""10/2026"",
  ""batchNumber"": ""B.No. A4219""
}
Return only valid raw JSON.";

            var aiResult = await CallVisionAiAsync(prompt, new[] { new VisionImageInput(imageBytes, string.IsNullOrEmpty(mimeType) ? "image/jpeg" : mimeType) });
            aiResult.Source = "AI Vision Catalog";

            // Multi-tier HD Studio Image Resolver Cascade (1. BWG -> 2. GroCart Master DB)
            if (aiResult.Success && !string.IsNullOrWhiteSpace(aiResult.Title))
            {
                await ResolveStudioHdImageAsync(aiResult);
            }

            return aiResult;
        }

        public async Task<AiProductScanResultDto> FindProductImageAndDetailsAsync(string query)
        {
            if (string.IsNullOrWhiteSpace(query))
                return new AiProductScanResultDto { Success = false };

            // 1. PRIMARY SOURCE (Tier 1): Bharat Wholesale Grocery (BWG)
            try
            {
                var bwgMatch = await _bwgCatalogService.FindBestMatchAsync(query);
                if (bwgMatch != null && !string.IsNullOrEmpty(bwgMatch.Title))
                {
                    bwgMatch.Source = "Bharat Wholesale Grocery (BWG)";
                    return bwgMatch;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("BWG search notice: {Message}", ex.Message);
            }

            // 2. SECONDARY SOURCE (Tier 2): Configured Vision AI (Indian FMCG / Quick-Commerce Catalog Specialist)
            string prompt = $@"You are a master catalog manager for Indian Quick-Commerce and Grocery platforms (like Blinkit, BigBasket, JioMart, and DMart).
A store manager provided this raw item name / barcode: ""{query}"".

Task:
1. Identify the exact standard Indian FMCG consumer packaged good.
2. Resolve abbreviations (e.g. '250G LION DATES' -> 'Lion Dates', '70G MAGGI MASALA' -> 'Maggi 2-Minute Masala Instant Noodles', 'FORTUNE REF 1L' -> 'Fortune Sunlite Refined Sunflower Oil', 'SURF EXCEL MATIC 1KG' -> 'Surf Excel Matic Front Load Detergent Powder').
3. Extract the accurate brand name (e.g. Nestle, Maggi, Fortune, Britannia, Parle, Amul, Dabur, Tata, Surf Excel, Ariel, Lion, Everest, MDH).
4. Extract the exact standard unit / pack size (e.g. '70 g', '250 g', '500 g', '1 kg', '5 kg', '200 ml', '500 ml', '1 L', '1 Unit').
5. Provide the official 2026 retail MRP in Indian Rupees (INR).
6. Pick the most accurate Category from: Dairy & Breakfast, Atta, Rice & Staples, Snacks & Munchies, Instant Foods, Beverages, Personal Care, Household, Bakery & Biscuits.
7. If known, provide a reliable product photo URL from Indian retail / manufacturer packaging or leave empty.
8. If there is a free promo (e.g. '20% Extra', 'Free Spoon Inside'), put in promoOffer.

Output a strict JSON object:
{{
  ""title"": ""Official Product Title"",
  ""brand"": ""Brand Name"",
  ""unitSize"": ""e.g. 500 g or 1 L"",
  ""promoOffer"": null,
  ""estimatedMrp"": 125.00,
  ""category"": ""Atta, Rice & Staples"",
  ""imageUrl"": """",
  ""description"": ""Authentic Indian retail pack.""
}}
Return ONLY valid raw JSON.";

            var aiResult = await CallVisionAiAsync(prompt, Array.Empty<VisionImageInput>());
            aiResult.Source = "AI Indian FMCG Catalog";

            if (aiResult.Success && !string.IsNullOrWhiteSpace(aiResult.Title))
            {
                await ResolveStudioHdImageAsync(aiResult);
                return aiResult;
            }

            return aiResult;
        }

        public async Task<string?> FindStudioPackshotUrlAsync(string brand, string productTitle, string unitSize)
        {
            string searchKey = $"{brand} {productTitle} {unitSize}".Trim();

            // 1. Check local GroCart Master DB & Products for existing clean HD photo (must physically exist)
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetService<ApplicationDbContext>();
                var env = scope.ServiceProvider.GetService<IWebHostEnvironment>();
                var webRoot = env?.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

                if (db != null)
                {
                    var brandLower = (brand ?? "").Trim().ToLower();
                    var titleLower = (productTitle ?? "").Trim().ToLower();

                    // Check verified master products
                    var masterProd = await db.MasterProducts
                        .Where(m => !string.IsNullOrEmpty(m.ImageUrl) && (m.Name.ToLower().Contains(titleLower) || titleLower.Contains(m.Name.ToLower())))
                        .Select(m => m.ImageUrl)
                        .FirstOrDefaultAsync();

                    if (!string.IsNullOrEmpty(masterProd))
                    {
                        if (masterProd.Contains(".blob.core.windows.net")) return masterProd;
                        if (masterProd.Contains("/uploads/products/"))
                        {
                            var fn = Path.GetFileName(masterProd.Split('?')[0]);
                            if (File.Exists(Path.Combine(webRoot, "uploads", "products", fn)))
                            {
                                return masterProd;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("DB photo lookup notice: {Message}", ex.Message);
            }

            // 2. Query BWG Indian catalog for studio packshot
            try
            {
                var bwgMatch = await _bwgCatalogService.FindBestMatchAsync(searchKey);
                if (bwgMatch != null && !string.IsNullOrEmpty(bwgMatch.ImageUrl))
                {
                    return bwgMatch.ImageUrl;
                }
            }
            catch { }

            // 3. Query configured Vision AI for high-resolution studio packshot URL
            try
            {
                string prompt = $@"You are a product imagery specialist for Indian grocery apps (Blinkit, BigBasket, Zepto).
For the product: '{brand} {productTitle} ({unitSize})', provide a verified direct image URL of the official packaging (white background studio packshot) from major Indian FMCG/retail sources if known, or return an empty string.

Output JSON:
{{
  ""imageUrl"": ""https://...""
}}
Return ONLY valid JSON.";

                var aiResult = await CallVisionAiAsync(prompt, Array.Empty<VisionImageInput>());
                if (aiResult != null && !string.IsNullOrWhiteSpace(aiResult.ImageUrl))
                {
                    return aiResult.ImageUrl;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("AI studio image finder notice: {Message}", ex.Message);
            }

            return null;
        }

        private async Task ResolveStudioHdImageAsync(AiProductScanResultDto item)
        {
            string searchKey = $"{item.Brand} {item.Title}".Trim();

            // 🌟 Tier 1: Bharat Wholesale (BWG) Verified HD Studio Photo
            try
            {
                var bwgMatch = await _bwgCatalogService.FindBestMatchAsync(searchKey);
                if (bwgMatch != null)
                {
                    if (!string.IsNullOrEmpty(bwgMatch.ImageUrl))
                    {
                        item.ImageUrl = bwgMatch.ImageUrl;
                        item.Source = "Bharat Wholesale (BWG)";
                        return;
                    }
                    if (item.EstimatedMrp <= 0 && bwgMatch.EstimatedMrp > 0)
                    {
                        item.EstimatedMrp = bwgMatch.EstimatedMrp;
                    }
                }
            }
            catch { }

            // 🌟 Tier 2: GroCart Master Catalog HD Studio Photo
            try
            {
                using var scope = _serviceProvider.CreateScope();
                var db = scope.ServiceProvider.GetService<ApplicationDbContext>();
                if (db != null)
                {
                    var brandLower = (item.Brand ?? "").ToLower();
                    var titleLower = (item.Title ?? "").ToLower();

                    var dbProduct = await db.Products
                        .Where(p => !string.IsNullOrEmpty(p.ImageUrl) && (p.Name.ToLower().Contains(brandLower) || p.Name.ToLower().Contains(titleLower)))
                        .Select(p => new { p.ImageUrl, p.Price })
                        .FirstOrDefaultAsync();

                    if (dbProduct != null && !string.IsNullOrEmpty(dbProduct.ImageUrl))
                    {
                        item.ImageUrl = dbProduct.ImageUrl;
                        item.Source = "GroCart Master Catalog HD";
                        return;
                    }
                }
            }
            catch { }
        }

        private async Task<AiProductScanResultDto> CallVisionAiAsync(string prompt, IReadOnlyList<VisionImageInput> images)
        {
            var aiResponse = await _visionAiClient.GenerateJsonAsync(prompt, images);
            if (!aiResponse.Success || string.IsNullOrWhiteSpace(aiResponse.JsonText))
            {
                return new AiProductScanResultDto { Success = false };
            }

            try
            {
                var parsed = JsonSerializer.Deserialize<AiProductScanResultDto>(
                    aiResponse.JsonText,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });

                if (parsed != null)
                {
                    parsed.Success = true;
                    return parsed;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Failed to parse Vision AI JSON from {Provider}: {Message}", aiResponse.Provider, ex.Message);
            }

            return new AiProductScanResultDto { Success = false };
        }
    }
}