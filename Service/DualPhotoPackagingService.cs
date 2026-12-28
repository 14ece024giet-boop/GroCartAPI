using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GroCartAPI.Service
{
    public class DualPhotoPackagingService : IDualPhotoPackagingService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly IBlobStorageService _blobStorageService;
        private readonly IProductStudioImageService _studioImageService;
        private readonly ILogger<DualPhotoPackagingService> _logger;

        public DualPhotoPackagingService(
            HttpClient httpClient,
            IConfiguration configuration,
            IBlobStorageService blobStorageService,
            IProductStudioImageService studioImageService,
            ILogger<DualPhotoPackagingService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _blobStorageService = blobStorageService;
            _studioImageService = studioImageService;
            _logger = logger;
        }

        private string GetApiKey()
        {
            var candidates = new[]
            {
                _configuration["Gemini:ApiKey"],
                Environment.GetEnvironmentVariable("Gemini__ApiKey"),
                Environment.GetEnvironmentVariable("GEMINI_API_KEY"),
                _configuration["GeminiApiKey"]
            };
            return candidates.FirstOrDefault(k => !string.IsNullOrWhiteSpace(k))?.Trim() ?? string.Empty;
        }

        public async Task<AiPackagingExtractionDto> ExtractPackagingDetailsAsync(
            string barcode,
            IFormFile frontPhoto,
            IFormFile? backPhoto,
            string requestBaseUrl,
            CancellationToken cancellationToken = default)
        {
            byte[] frontBytes;
            using (var ms = new MemoryStream())
            {
                await frontPhoto.CopyToAsync(ms, cancellationToken);
                frontBytes = ms.ToArray();
            }

            byte[]? backBytes = null;
            string? backMime = null;
            if (backPhoto != null && backPhoto.Length > 0)
            {
                using var ms = new MemoryStream();
                await backPhoto.CopyToAsync(ms, cancellationToken);
                backBytes = ms.ToArray();
                backMime = backPhoto.ContentType;
            }

            // Save actual uploaded images to storage to get genuine URLs
            string frontImageUrl = await _blobStorageService.UploadImageAsync(frontPhoto, "products");
            string? backImageUrl = null;
            if (backPhoto != null && backPhoto.Length > 0)
            {
                backImageUrl = await _blobStorageService.UploadImageAsync(backPhoto, "products");
            }

            return await ExtractInternalAsync(
                barcode,
                frontBytes,
                frontPhoto.ContentType ?? "image/jpeg",
                backBytes,
                backMime ?? "image/jpeg",
                frontImageUrl,
                backImageUrl,
                cancellationToken);
        }

        public async Task<AiPackagingExtractionDto> ExtractPackagingDetailsAsync(
            string barcode,
            byte[] frontBytes,
            string frontMime,
            byte[]? backBytes,
            string? backMime,
            string requestBaseUrl,
            CancellationToken cancellationToken = default)
        {
            // Save raw bytes to storage
            string frontFileName = $"{Guid.NewGuid():N}.jpg";
            using var frontMs = new MemoryStream(frontBytes);
            string frontImageUrl = await _blobStorageService.UploadStreamAsync(frontMs, frontFileName, frontMime, "products");

            string? backImageUrl = null;
            if (backBytes != null && backBytes.Length > 0)
            {
                string backFileName = $"{Guid.NewGuid():N}.jpg";
                using var backMs = new MemoryStream(backBytes);
                backImageUrl = await _blobStorageService.UploadStreamAsync(backMs, backFileName, backMime ?? "image/jpeg", "products");
            }

            return await ExtractInternalAsync(
                barcode,
                frontBytes,
                frontMime,
                backBytes,
                backMime,
                frontImageUrl,
                backImageUrl,
                cancellationToken);
        }

        private async Task<AiPackagingExtractionDto> ExtractInternalAsync(
            string barcode,
            byte[] frontBytes,
            string frontMime,
            byte[]? backBytes,
            string? backMime,
            string frontImageUrl,
            string? backImageUrl,
            CancellationToken cancellationToken)
        {
            var fallback = new AiPackagingExtractionDto
            {
                Barcode = barcode,
                FrontImage = frontImageUrl,
                BackImage = backImageUrl,
                ReviewRequired = true,
                Success = false,
                ErrorMessage = "Extraction not completed",
                NetContent = new NetContentDto { Value = null, Unit = "Unit" }
            };

            string apiKey = GetApiKey();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogWarning("❌ [AI Vision] Gemini API Key missing in DualPhotoPackagingService");
                fallback.ErrorMessage = "Gemini API Key missing on server configuration";
                return fallback;
            }

            // 🌐 Pre-flight DNS check for Google Generative AI host
            try
            {
                var hostAddresses = await Dns.GetHostAddressesAsync("generativelanguage.googleapis.com", cancellationToken);
                _logger.LogInformation("🌐 [AI Vision DNS] Resolved generativelanguage.googleapis.com -> {IPs}",
                    string.Join(", ", hostAddresses.Select(ip => ip.ToString())));
            }
            catch (Exception dnsEx)
            {
                _logger.LogError(dnsEx, "❌ [AI Vision DNS] Name resolution failed for generativelanguage.googleapis.com");
            }

            string prompt = $@"You are a master retail packaging extraction expert specializing in physical consumer packaging stamps, labels, and printed text.
Inspect the provided product packaging photo(s) (Front photo, and optional Back photo).
Extract ONLY factual information visibly printed or stamped on the packaging.

CRITICAL INSTRUCTIONS:
1. ZERO HALLUCINATION: Extract ONLY facts visibly printed or stamped on the packaging. If a field is not printed or not readable, set it to null. Never guess or fabricate purchase prices, selling prices, or unprinted specifications.
2. PRODUCT NAME: Extract the exact official product name and variant (e.g. 'Clinic Plus Strong & Long Health Shampoo', 'Maggi 2-Minute Masala Noodles', 'Tata Salt Vacuum Evaporated').
3. BRAND: Extract the primary brand name (e.g. 'Clinic Plus', 'Maggi', 'Tata', 'Classmate', 'Reynolds', 'Cosco', 'Yonex').
4. SECTION: Identify the true retail vertical — strictly one of:
   'Grocery', 'Stationery', 'Sports', 'Electronics', 'Pharmacy'.
   - Food, drinks, snacks, staples, dairy, oils, spices, shampoo/soap, home cleaning -> 'Grocery'
   - Notebooks, pens, pencils, office/school supplies, art & craft -> 'Stationery'
   - Cricket, football, badminton, gym weights, fitness gear, sportswear -> 'Sports'
   - Chargers, cables, earphones, power banks, bulbs/gadgets -> 'Electronics'
   - Medicines, bandages, first-aid, vitamins/supplements -> 'Pharmacy'
5. CATEGORY: Specific retail category matching the item (e.g. 'Dairy & Breakfast', 'Atta, Rice & Staples', 'Snacks & Munchies', 'Instant Foods', 'Beverages', 'Personal Care', 'Household', 'Bakery & Biscuits', 'Spices & Masalas', 'Oils & Ghee', 'General Grocery', 'Notebooks & Registers', 'Pens & Writing', 'Art & Craft', 'Office Supplies', 'Cricket & Outdoor', 'Fitness & Gym', 'Badminton & Tennis', 'Mobile Accessories', 'First Aid & Health').
5. NET CONTENT:
   - Extract numeric quantity into 'value' (e.g. 180, 250, 1, 500, 10).
   - Extract standard unit into 'unit': strictly one of 'g', 'kg', 'ml', 'L', 'pcs', 'Unit'.
   - Example: '180 ml' -> value: 180, unit: 'ml'. '1 kg' -> value: 1, unit: 'kg'. '250 gm' -> value: 250, unit: 'g'.
6. MRP: Extract the printed maximum retail price (MRP) in Indian Rupees (INR) as a numeric value (e.g. 199.00). If unclear or not printed, set to null.
7. MANUFACTURER: Extract printed manufacturer, packed by, or marketed by company name and city if visible, otherwise null.
8. HSN CODE: Extract HSN code if printed on the label, otherwise null.
9. INGREDIENTS: Extract the list of ingredients from the back panel if visible, otherwise null.
10. MFG DATE: Look for 'PKD', 'Mfg Date', or manufacturing stamp (e.g. '08/2025'), otherwise null.
11. EXPIRY DATE: Look for 'Expiry', 'Best Before', or 'Use By' stamp (e.g. '08/2027'), otherwise null.
12. BATCH NUMBER: Look for 'B.No.', 'Batch', or 'Lot No.' (e.g. 'B4129'), otherwise null.
13. BARCODE: If a numeric EAN/UPC barcode (8-14 digits) is printed below the barcode bars on the packaging, extract those digits into 'barcode'; otherwise keep ""{barcode}"".

Return STRICT JSON matching this schema:
{{
  ""barcode"": ""{barcode}"",
  ""productName"": ""Example Shampoo"",
  ""brand"": ""Example Brand"",
  ""section"": ""Grocery"",
  ""category"": ""Personal Care"",
  ""netContent"": {{
    ""value"": 180,
    ""unit"": ""ml""
  }},
  ""mrp"": 199.00,
  ""manufacturer"": null,
  ""hsnCode"": null,
  ""ingredients"": null,
  ""mfgDate"": null,
  ""expiryDate"": null,
  ""batchNumber"": null,
  ""reviewRequired"": true
}}";

            var partsList = new System.Collections.Generic.List<object>
            {
                new { text = prompt },
                new
                {
                    inline_data = new
                    {
                        mime_type = string.IsNullOrWhiteSpace(frontMime) ? "image/jpeg" : frontMime,
                        data = Convert.ToBase64String(frontBytes)
                    }
                }
            };

            if (backBytes != null && backBytes.Length > 0)
            {
                partsList.Add(new
                {
                    inline_data = new
                    {
                        mime_type = string.IsNullOrWhiteSpace(backMime) ? "image/jpeg" : backMime,
                        data = Convert.ToBase64String(backBytes)
                    }
                });
            }

            var requestBody = new
            {
                contents = new[]
                {
                    new { parts = partsList.ToArray() }
                },
                generationConfig = new
                {
                    response_mime_type = "application/json",
                    temperature = 0.05
                }
            };

            string configuredModel = _configuration["Gemini:Model"] ?? "gemini-3-flash-preview";
            var modelCandidates = new[]
            {
                configuredModel,
                "gemini-3-flash-preview",
                "gemini-3.1-flash-image",
                "gemini-3.8-flash"
            }.Distinct().ToArray();

            foreach (var model in modelCandidates)
            {
                string endpoint = $"https://generativelanguage.googleapis.com/v1beta/models/{model}:generateContent?key={apiKey}";
                _logger.LogInformation("🚀 [AI Vision] Dispatching Gemini Vision request. Model: {Model}, Barcode: {Barcode}, FrontSize: {FrontBytes} bytes, BackSize: {BackBytes} bytes",
                    model, barcode, frontBytes.Length, backBytes?.Length ?? 0);

                var sw = Stopwatch.StartNew();
                try
                {
                    using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    cts.CancelAfter(TimeSpan.FromSeconds(25));

                    var content = new StringContent(JsonSerializer.Serialize(requestBody), Encoding.UTF8, "application/json");
                    var response = await _httpClient.PostAsync(endpoint, content, cts.Token);
                    sw.Stop();

                    _logger.LogInformation("📡 [AI Vision] Gemini model {Model} returned HTTP {StatusCode} ({ElapsedMs} ms)", model, response.StatusCode, sw.ElapsedMilliseconds);

                    if (response.IsSuccessStatusCode)
                    {
                        var responseJson = await response.Content.ReadAsStringAsync(cts.Token);
                        using var doc = JsonDocument.Parse(responseJson);

                        if (doc.RootElement.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
                        {
                            var parts = candidates[0].GetProperty("content").GetProperty("parts");
                            string? rawJson = null;
                            foreach (var part in parts.EnumerateArray())
                            {
                                if (part.TryGetProperty("text", out var textProp))
                                {
                                    rawJson = textProp.GetString();
                                    if (!string.IsNullOrWhiteSpace(rawJson)) break;
                                }
                            }

                            _logger.LogInformation("📝 [AI Vision Raw Response ({Model})]: {RawJson}", model, rawJson ?? "(null)");

                            if (!string.IsNullOrWhiteSpace(rawJson))
                            {
                                string cleaned = CleanJsonPayload(rawJson);
                                var parsed = JsonSerializer.Deserialize<AiPackagingExtractionDto>(cleaned, new JsonSerializerOptions
                                {
                                    PropertyNameCaseInsensitive = true
                                });

                                if (parsed != null && !string.IsNullOrWhiteSpace(parsed.ProductName))
                                {
                                    bool callerProvidedRealBarcode = !string.IsNullOrWhiteSpace(barcode)
                                        && !barcode.StartsWith("PACK", StringComparison.OrdinalIgnoreCase)
                                        && barcode.All(char.IsDigit)
                                        && barcode.Length >= 8;

                                    string aiBarcodeDigits = new string((parsed.Barcode ?? string.Empty).Where(char.IsDigit).ToArray());
                                    string effectiveBarcode = callerProvidedRealBarcode
                                        ? barcode
                                        : (aiBarcodeDigits.Length >= 8 && aiBarcodeDigits.Length <= 14 ? aiBarcodeDigits : barcode);

                                    if (!string.IsNullOrWhiteSpace(parsed.Section))
                                    {
                                        parsed.SectionName = parsed.Section.Trim();
                                    }

                                    if (parsed.NetContent != null)
                                    {
                                        parsed.NetContent.Unit = NormalizeUnit(parsed.NetContent.Unit);
                                    }
                                    else
                                    {
                                        parsed.NetContent = new NetContentDto { Value = null, Unit = "Unit" };
                                    }

                                    string? unitSizeStr = parsed.NetContent.Value.HasValue
                                        ? $"{parsed.NetContent.Value} {parsed.NetContent.Unit}".Trim()
                                        : null;

                                    parsed.Barcode = effectiveBarcode;
                                    parsed.FrontImage = frontImageUrl;
                                    parsed.RawUploadedFrontImage = frontImageUrl;
                                    parsed.BackImage = backImageUrl;

                                    // Automatically search online / catalog / studio packshot based on extracted details
                                    try
                                    {
                                        var studioResult = await _studioImageService.ResolveAndSearchStudioImagesAsync(
                                            effectiveBarcode,
                                            parsed.ProductName,
                                            parsed.Brand,
                                            unitSizeStr,
                                            frontBytes,
                                            frontMime,
                                            frontImageUrl,
                                            cancellationToken);

                                        if (studioResult.SuggestedImageUrls.Count > 0)
                                        {
                                            parsed.SuggestedImages = studioResult.SuggestedImageUrls;
                                        }

                                        if (!string.IsNullOrWhiteSpace(studioResult.PrimaryImageUrl))
                                        {
                                            parsed.FrontImage = studioResult.PrimaryImageUrl;
                                            _logger.LogInformation("✨ [AI Vision Studio Packshot] Attached {Source} image: {Url} ({Total} candidates)",
                                                studioResult.Source, studioResult.PrimaryImageUrl, parsed.SuggestedImages.Count);
                                        }
                                    }
                                    catch (Exception studioEx)
                                    {
                                        _logger.LogWarning(studioEx, "⚠️ [AI Vision Studio Packshot] Warning generating studio packshot: {Message}", studioEx.Message);
                                    }

                                    parsed.ReviewRequired = true;
                                    parsed.Success = true;
                                    parsed.ErrorMessage = null;

                                    _logger.LogInformation("🎉 [AI Vision Extracted Facts ({Model})]: Product='{Name}', Brand='{Brand}', Category='{Cat}', Barcode='{Barcode}', MRP=₹{Mrp}, Size={NetVal} {NetUnit}, Mfr='{Mfr}'",
                                        model, parsed.ProductName, parsed.Brand, parsed.Category, parsed.Barcode, parsed.Mrp, parsed.NetContent?.Value, parsed.NetContent?.Unit, parsed.Manufacturer);

                                    return parsed;
                                }
                            }
                        }

                        _logger.LogWarning("⚠️ [AI Vision] Model {Model} returned empty candidates, trying next candidate...", model);
                    }
                    else
                    {
                        var error = await response.Content.ReadAsStringAsync(cts.Token);
                        _logger.LogWarning("⚠️ [AI Vision HTTP Error] Model {Model} returned HTTP {StatusCode}: {Error}. Trying next candidate...", model, response.StatusCode, error);
                        fallback.ErrorMessage = $"Gemini {model} returned HTTP {(int)response.StatusCode}";
                    }
                }
                catch (Exception ex)
                {
                    sw.Stop();
                    _logger.LogWarning(ex, "⚠️ [AI Vision Exception] Error on model {Model} after {ElapsedMs} ms. Trying next candidate...", model, sw.ElapsedMilliseconds);
                    fallback.ErrorMessage = $"{model}: {ex.Message}";
                }
            }

            return fallback;
        }

        private static string NormalizeUnit(string? unit)
        {
            if (string.IsNullOrWhiteSpace(unit)) return "Unit";
            string lower = unit.Trim().ToLowerInvariant();
            if (lower == "g" || lower == "gm" || lower == "gms" || lower == "gram" || lower == "grams") return "g";
            if (lower == "kg" || lower == "kgs" || lower == "kilogram") return "kg";
            if (lower == "ml" || lower == "mls" || lower == "millilitre") return "ml";
            if (lower == "l" || lower == "ltr" || lower == "litre" || lower == "liters") return "L";
            if (lower == "pcs" || lower == "pc" || lower == "piece") return "pcs";
            return "Unit";
        }

        private static string CleanJsonPayload(string raw)
        {
            var cleaned = raw.Trim();
            if (cleaned.StartsWith("```json", StringComparison.OrdinalIgnoreCase))
                cleaned = cleaned.Substring(7);
            else if (cleaned.StartsWith("```"))
                cleaned = cleaned.Substring(3);

            if (cleaned.EndsWith("```"))
                cleaned = cleaned.Substring(0, cleaned.Length - 3);

            return cleaned.Trim();
        }
    }
}

