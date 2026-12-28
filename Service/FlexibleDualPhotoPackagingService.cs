using System.Text.Json;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;

namespace GroCartAPI.Service
{
    /// <summary>
    /// Provider-agnostic Dual-Photo Packaging AI service implementing IDualPhotoPackagingService.
    /// Delegates vision extraction to IVisionAiProviderClient (Gemini / Claude / OpenAiCompatible)
    /// and resolves verified studio packshots via IProductStudioImageService.
    /// </summary>
    public sealed class FlexibleDualPhotoPackagingService : IDualPhotoPackagingService
    {
        private readonly IVisionAiProviderClient _visionAiClient;
        private readonly IBlobStorageService _blobStorageService;
        private readonly IProductStudioImageService _studioImageService;
        private readonly ILogger<FlexibleDualPhotoPackagingService> _logger;

        public FlexibleDualPhotoPackagingService(
            IVisionAiProviderClient visionAiClient,
            IBlobStorageService blobStorageService,
            IProductStudioImageService studioImageService,
            ILogger<FlexibleDualPhotoPackagingService> logger)
        {
            _visionAiClient = visionAiClient;
            _blobStorageService = blobStorageService;
            _studioImageService = studioImageService;
            _logger = logger;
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
            if (backPhoto != null && backPhoto.Length > 0)
            {
                using var msBack = new MemoryStream();
                await backPhoto.CopyToAsync(msBack, cancellationToken);
                backBytes = msBack.ToArray();
            }

            return await ExtractPackagingDetailsAsync(
                barcode,
                frontBytes,
                frontPhoto.ContentType ?? "image/jpeg",
                backBytes,
                backPhoto?.ContentType,
                requestBaseUrl,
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
            string safeFrontMime = string.IsNullOrWhiteSpace(frontMime) ? "image/jpeg" : frontMime;
            string frontExt = GetExtensionFromMime(safeFrontMime);

            string? frontUrl = null;
            string? backUrl = null;

            try
            {
                using var frontStream = new MemoryStream(frontBytes);
                frontUrl = await _blobStorageService.UploadStreamAsync(
                    frontStream,
                    $"pack_front_{Guid.NewGuid():N}{frontExt}",
                    safeFrontMime,
                    "products");
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [PackagingAI] Front photo upload warning: {Message}", ex.Message);
            }

            if (backBytes != null && backBytes.Length > 0)
            {
                string safeBackMime = string.IsNullOrWhiteSpace(backMime) ? "image/jpeg" : backMime;
                string backExt = GetExtensionFromMime(safeBackMime);
                try
                {
                    using var backStream = new MemoryStream(backBytes);
                    backUrl = await _blobStorageService.UploadStreamAsync(
                        backStream,
                        $"pack_back_{Guid.NewGuid():N}{backExt}",
                        safeBackMime,
                        "products");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("⚠️ [PackagingAI] Back photo upload warning: {Message}", ex.Message);
                }
            }

            var images = new List<VisionImageInput>
            {
                new(frontBytes, safeFrontMime)
            };
            if (backBytes != null && backBytes.Length > 0)
            {
                images.Add(new VisionImageInput(backBytes, string.IsNullOrWhiteSpace(backMime) ? "image/jpeg" : backMime));
            }

            string prompt = BuildExtractionPrompt(barcode, images.Count > 1);
            var aiResponse = await _visionAiClient.GenerateJsonAsync(prompt, images, cancellationToken);

            if (!aiResponse.Success)
            {
                return new AiPackagingExtractionDto
                {
                    Success = false,
                    Barcode = barcode,
                    FrontImage = frontUrl,
                    RawUploadedFrontImage = frontUrl,
                    BackImage = backUrl,
                    ReviewRequired = true,
                    ErrorMessage = aiResponse.ErrorMessage ?? "AI packaging extraction failed."
                };
            }

            var dto = ParseExtractionDto(aiResponse.JsonText, barcode);
            dto.FrontImage = frontUrl;
            dto.RawUploadedFrontImage = frontUrl;
            dto.BackImage = backUrl;
            dto.ReviewRequired = true;

            if (!dto.Success || string.IsNullOrWhiteSpace(dto.ProductName))
            {
                return dto;
            }

            string unitString = FormatNetContent(dto.NetContent);
            string effectiveBarcode = !string.IsNullOrWhiteSpace(dto.Barcode) ? dto.Barcode : barcode;

            try
            {
                var studio = await _studioImageService.ResolveAndSearchStudioImagesAsync(
                    effectiveBarcode,
                    dto.ProductName,
                    dto.Brand,
                    unitString,
                    frontBytes,
                    safeFrontMime,
                    frontUrl,
                    cancellationToken);

                if (!string.IsNullOrWhiteSpace(studio.PrimaryImageUrl))
                {
                    dto.FrontImage = studio.PrimaryImageUrl;
                }
                if (studio.SuggestedImageUrls.Count > 0)
                {
                    dto.SuggestedImages = studio.SuggestedImageUrls;
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [PackagingAI] Studio image lookup fallback: {Message}", ex.Message);
            }

            return dto;
        }

        private static string BuildExtractionPrompt(string barcode, bool hasBackPhoto)
        {
            string photoCountText = hasBackPhoto
                ? "You are given TWO photos of the same retail product (1st = front pack, 2nd = back/nutrition/MRP label)."
                : "You are given ONE photo of the retail product front packaging.";

            return $@"You are a precision Indian retail catalog OCR & packaging extraction engine (Blinkit / Zepto / BigBasket standard).
{photoCountText}
Scanned barcode hint (if any): ""{barcode}""

Rules:
- Read ONLY what is clearly printed on the packaging. Do not guess or invent facts.
- Extract the official product name including variant/flavor (without promotional fluff).
- Identify the store section from: Grocery, Stationery, Sports, Electronics, Personal Care, Household, Bakery, Beverages.
- For netContent, extract numeric `value` and short `unit` (`g`, `kg`, `ml`, `L`, `pcs`, `Unit`).
- Extract numeric `mrp` in INR if printed (else null).
- Extract `mfgDate`, `expiryDate`, `batchNumber`, `manufacturer`, `hsnCode`, `ingredients` if legible (else null).
- If a numeric EAN/UPC barcode is printed on the back label and scanned barcode starts with 'PACK', put the printed numeric barcode in `barcode`.

Return STRICT raw JSON matching this exact schema:
{{
  ""barcode"": ""890..."",
  ""productName"": ""Official Product Name"",
  ""brand"": ""Brand Name"",
  ""section"": ""Grocery"",
  ""category"": ""Specific Category"",
  ""netContent"": {{ ""value"": 200, ""unit"": ""g"" }},
  ""mrp"": 120.00,
  ""manufacturer"": null,
  ""hsnCode"": null,
  ""ingredients"": null,
  ""mfgDate"": null,
  ""expiryDate"": null,
  ""batchNumber"": null
}}";
        }

        private AiPackagingExtractionDto ParseExtractionDto(string jsonText, string fallbackBarcode)
        {
            try
            {
                using var doc = JsonDocument.Parse(jsonText);
                var root = doc.RootElement;

                string extractedBarcode = ReadString(root, "barcode") ?? string.Empty;
                string productName = ReadString(root, "productName") ?? ReadString(root, "title") ?? string.Empty;
                string brand = ReadString(root, "brand") ?? "Generic";
                string? section = ReadString(root, "section");
                string category = ReadString(root, "category") ?? "General Grocery";

                var netContent = new NetContentDto { Value = 1, Unit = "Unit" };
                if (root.TryGetProperty("netContent", out var ncProp) && ncProp.ValueKind == JsonValueKind.Object)
                {
                    if (ncProp.TryGetProperty("value", out var valProp) && valProp.ValueKind == JsonValueKind.Number && valProp.TryGetDouble(out double d))
                        netContent.Value = d;
                    string? unit = ReadString(ncProp, "unit");
                    if (!string.IsNullOrWhiteSpace(unit))
                        netContent.Unit = NormalizeShortUnit(unit);
                }

                decimal? mrp = null;
                if (root.TryGetProperty("mrp", out var mrpProp))
                {
                    if (mrpProp.ValueKind == JsonValueKind.Number && mrpProp.TryGetDecimal(out decimal m))
                        mrp = m;
                    else if (mrpProp.ValueKind == JsonValueKind.String && decimal.TryParse(mrpProp.GetString(), out decimal mStr))
                        mrp = mStr;
                }

                string finalBarcode = !string.IsNullOrWhiteSpace(fallbackBarcode) &&
                                      !fallbackBarcode.StartsWith("PACK", StringComparison.OrdinalIgnoreCase)
                    ? fallbackBarcode
                    : (!string.IsNullOrWhiteSpace(extractedBarcode) ? extractedBarcode : fallbackBarcode);

                bool hasName = !string.IsNullOrWhiteSpace(productName);
                return new AiPackagingExtractionDto
                {
                    Success = hasName,
                    Barcode = finalBarcode,
                    ProductName = productName.Trim(),
                    Brand = string.IsNullOrWhiteSpace(brand) ? "Generic" : brand.Trim(),
                    Section = section,
                    Category = category,
                    NetContent = netContent,
                    Mrp = mrp > 0 ? mrp : null,
                    Manufacturer = ReadString(root, "manufacturer"),
                    HsnCode = ReadString(root, "hsnCode"),
                    Ingredients = ReadString(root, "ingredients"),
                    MfgDate = ReadString(root, "mfgDate"),
                    ExpiryDate = ReadString(root, "expiryDate"),
                    BatchNumber = ReadString(root, "batchNumber"),
                    ReviewRequired = true,
                    ErrorMessage = hasName ? null : "AI could not read a clear product name from the packaging."
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning("⚠️ [PackagingAI] JSON parse failed: {Message}", ex.Message);
                return new AiPackagingExtractionDto
                {
                    Success = false,
                    Barcode = fallbackBarcode,
                    ReviewRequired = true,
                    ErrorMessage = "AI response could not be parsed cleanly."
                };
            }
        }

        private static string? ReadString(JsonElement root, string propertyName)
        {
            if (!root.TryGetProperty(propertyName, out var prop)) return null;
            if (prop.ValueKind == JsonValueKind.Null || prop.ValueKind == JsonValueKind.Undefined) return null;
            string? val = prop.ValueKind == JsonValueKind.String ? prop.GetString() : prop.ToString();
            return string.IsNullOrWhiteSpace(val) ? null : val.Trim();
        }

        private static string NormalizeShortUnit(string unit)
        {
            string u = unit.Trim();
            if (u.Equals("gm", StringComparison.OrdinalIgnoreCase) ||
                u.Equals("gms", StringComparison.OrdinalIgnoreCase) ||
                u.Equals("gram", StringComparison.OrdinalIgnoreCase) ||
                u.Equals("grams", StringComparison.OrdinalIgnoreCase))
                return "g";
            if (u.Equals("kgs", StringComparison.OrdinalIgnoreCase) || u.Equals("kilogram", StringComparison.OrdinalIgnoreCase))
                return "kg";
            if (u.Equals("mls", StringComparison.OrdinalIgnoreCase) || u.Equals("millilitre", StringComparison.OrdinalIgnoreCase))
                return "ml";
            if (u.Equals("l", StringComparison.OrdinalIgnoreCase) || u.Equals("litre", StringComparison.OrdinalIgnoreCase) ||
                u.Equals("liter", StringComparison.OrdinalIgnoreCase) || u.Equals("ltr", StringComparison.OrdinalIgnoreCase))
                return "L";
            if (u.Equals("piece", StringComparison.OrdinalIgnoreCase) || u.Equals("pieces", StringComparison.OrdinalIgnoreCase))
                return "pcs";
            return u;
        }

        private static string FormatNetContent(NetContentDto nc)
        {
            if (nc.Value is null || nc.Value <= 0 || string.IsNullOrWhiteSpace(nc.Unit))
                return string.Empty;
            return $"{nc.Value} {nc.Unit}".Trim();
        }

        private static string GetExtensionFromMime(string mime)
        {
            if (mime.Contains("png", StringComparison.OrdinalIgnoreCase)) return ".png";
            if (mime.Contains("webp", StringComparison.OrdinalIgnoreCase)) return ".webp";
            return ".jpg";
        }
    }
}
