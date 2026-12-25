using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using GroCartAPI.Database;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GroCartAPI.Service
{
    public class ExcelCatalogImportService : IExcelCatalogImportService
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ExcelCatalogImportService> _logger;

        private static readonly string[] RecognizedBrands = new[]
        {
            "AMUL", "BRITANNIA", "NESTLE", "MAGGI", "CADBURY", "PARLE", "TATA", "FORTUNE", "DABUR",
            "HIMALAYA", "PATANJALI", "DETTOL", "DOVE", "LUX", "LIFEBUOY", "SURF EXCEL", "ARIEL", "GHADI",
            "TIDE", "VEEBA", "LION", "COLGATE", "PEPSODENT", "HEAD & SHOULDERS", "SUNSILK", "CLINIC PLUS",
            "GILLETTE", "EVEREST", "MDH", "CATCH", "AASHIRVAAD", "SAFFOLA", "HALDIRAM", "BIKANO", "BALAJI",
            "LAYS", "KURKURE", "BINGO", "GODREJ", "NIVEA", "PONDS", "VASELINE", "VICKS", "HORLICKS", "BOOST",
            "COMPLAN", "BOURNVITA", "LIPTON", "RED LABEL", "TAJ MAHAL", "BRU", "NESCAFE", "HARPIC", "LIZOL",
            "VIM", "PRIL", "EXO", "GOOD KNIGHT", "ALL OUT", "HIT", "EMAMI", "BOROPLUS", "BEARDO",
            "AYUR", "JOY", "GARNIER", "CLEAN & CLEAR", "PARACHUTE", "BAJAJ", "NAV RATNA", "BIOTIQUE", "MTR",
            "REAL", "FROOTI", "MAAZA", "THUMS UP", "COCA COLA", "PEPSI", "SPRITE", "LIMCA", "STRING",
            "LAKME", "FAIR & LOVELY", "GLOW & LOVELY", "CLOSEUP", "CLOSE UP", "PEARS", "MEDIMIX", "CINTHOL",
            "WHEEL", "RIN", "COMFORT", "VANISH", "SANIFRESH", "COLIN", "BAYER", "MUG", "CELLO", "MILTON"
        };

        public ExcelCatalogImportService(ApplicationDbContext db, ILogger<ExcelCatalogImportService> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task<CatalogImportResultDto> ImportMasterProductsFromExcelAsync(Stream fileStream)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            _logger.LogInformation("🚀 Starting high-speed Master Catalog Excel ingestion...");

            // 1. Preload & Cache Brands & Categories into memory for fast dictionary lookups
            var brandMap = await _db.Brands
                .ToDictionaryAsync(b => b.Name.Trim().ToUpper(), b => b.Id, StringComparer.OrdinalIgnoreCase);

            var categoryMap = await _db.Categories
                .ToDictionaryAsync(c => c.Name.Trim().ToUpper(), c => c.Id, StringComparer.OrdinalIgnoreCase);

            // Ensure baseline categories exist
            var defaultCategoryNames = new Dictionary<string, (string DisplayName, decimal MinMargin)>
            {
                { "ATTA, RICE, OILS & STAPLES", ("Atta, Rice, Oils & Staples", 8.0m) },
                { "PERSONAL CARE & BEAUTY", ("Personal Care & Beauty", 15.0m) },
                { "SPICES, MASALAS & SEASONINGS", ("Spices, Masalas & Seasonings", 18.0m) },
                { "SNACKS, BISCUITS & INSTANT FOODS", ("Snacks, Biscuits & Instant Foods", 12.0m) },
                { "FRESH DAIRY & REFRIGERATED", ("Fresh Dairy & Refrigerated", 6.0m) },
                { "DRY FRUITS & NUTS", ("Dry Fruits & Nuts", 14.0m) },
                { "CHOCOLATES & CONFECTIONERY", ("Chocolates & Confectionery", 15.0m) },
                { "BEVERAGES, TEA & COFFEE", ("Beverages, Tea & Coffee", 10.0m) },
                { "CLEANING & HOUSEHOLD ESSENTIALS", ("Cleaning & Household Essentials", 12.0m) },
                { "BABY CARE & ESSENTIALS", ("Baby Care & Essentials", 10.0m) },
                { "GENERAL GROCERY", ("General Grocery", 10.0m) }
            };

            int newCategoriesCount = 0;
            foreach (var kvp in defaultCategoryNames)
            {
                if (!categoryMap.ContainsKey(kvp.Key))
                {
                    var cat = new Category
                    {
                        Name = kvp.Value.DisplayName,
                        MinMarginPercent = kvp.Value.MinMargin,
                        TargetMarginPercent = kvp.Value.MinMargin + 5.0m,
                        HighMarginPercent = kvp.Value.MinMargin + 10.0m,
                        ProfileType = CategoryProfileType.DefaultGeneralFMCG
                    };
                    _db.Categories.Add(cat);
                    await _db.SaveChangesAsync();
                    categoryMap[kvp.Key] = cat.Id;
                    newCategoriesCount++;
                }
            }

            int defaultCatId = categoryMap["GENERAL GROCERY"];

            // 2. Preload existing MasterProducts Barcodes to avoid duplicate inserts
            var existingBarcodes = (await _db.MasterProducts
                .Where(m => !string.IsNullOrEmpty(m.Barcode))
                .Select(m => m.Barcode!)
                .ToListAsync())
                .ToHashSet();

            int newBrandsCount = 0;
            int totalRows = 0;
            int importedCount = 0;

            // 3. Parse Excel (.xlsx) from ZIP stream in memory
            using (var zip = new ZipArchive(fileStream, ZipArchiveMode.Read, leaveOpen: true))
            {
                // Read shared strings
                var sharedStrings = new List<string>();
                var stringEntry = zip.GetEntry("xl/sharedStrings.xml");
                if (stringEntry != null)
                {
                    using var s = stringEntry.Open();
                    using var reader = XmlReader.Create(s);
                    while (reader.Read())
                    {
                        if (reader.NodeType == XmlNodeType.Element && reader.LocalName == "si")
                        {
                            var doc = new XmlDocument();
                            doc.Load(reader.ReadSubtree());
                            sharedStrings.Add(doc.InnerText ?? "");
                        }
                    }
                }

                // Read worksheet
                var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
                if (sheetEntry == null)
                {
                    return new CatalogImportResultDto
                    {
                        Success = false,
                        Message = "Invalid Excel workbook: sheet1.xml not found."
                    };
                }

                var batchToInsert = new List<MasterProduct>();

                using (var ws = sheetEntry.Open())
                using (var r = XmlReader.Create(ws))
                {
                    while (r.Read())
                    {
                        if (r.NodeType == XmlNodeType.Element && r.LocalName == "row")
                        {
                            totalRows++;
                            int rowNum = 0;
                            int.TryParse(r.GetAttribute("r"), out rowNum);
                            if (rowNum < 5) continue; // Skip header rows

                            var doc = new XmlDocument();
                            doc.Load(r.ReadSubtree());
                            var cells = doc.SelectNodes("//*[local-name()='c']");
                            if (cells == null) continue;

                            string colB = "", colQ = "", colK = "";

                            foreach (XmlNode c in cells)
                            {
                                string cellRef = c.Attributes?["r"]?.Value ?? "";
                                string type = c.Attributes?["t"]?.Value ?? "";
                                string rawVal = c["v"]?.InnerText ?? "";

                                string textVal = rawVal;
                                if (type == "s" && int.TryParse(rawVal, out int strIdx) && strIdx < sharedStrings.Count)
                                {
                                    textVal = sharedStrings[strIdx];
                                }

                                if (cellRef.StartsWith("B")) colB = textVal.Trim();
                                else if (cellRef.StartsWith("Q")) colQ = textVal.Trim();
                                else if (cellRef.StartsWith("K")) colK = rawVal.Trim();
                            }

                            if (string.IsNullOrWhiteSpace(colB)) continue;

                            string rawName = colB;
                            string? barcode = !string.IsNullOrWhiteSpace(colQ) ? colQ.TrimStart('+').Trim() : null;
                            decimal mrp = 0;
                            decimal.TryParse(colK, out mrp);

                            // Clean and standardize product title
                            string cleanName = Regex.Replace(rawName, @"^[.\s]+", "");
                            cleanName = Regex.Replace(cleanName, @"\s+", " ").Trim();
                            if (cleanName.Length > 200) cleanName = cleanName.Substring(0, 200);

                            // Check duplicate barcode
                            if (!string.IsNullOrEmpty(barcode) && existingBarcodes.Contains(barcode))
                            {
                                continue;
                            }

                            // Extract Pack Unit Size
                            var unitMatch = Regex.Match(cleanName, @"\b(\d+(\.\d+)?\s*(KG|GM|G|ML|LTR|L|PC|PCS|PACK|TABLETS|SACHET|CAPSULES))\b", RegexOptions.IgnoreCase);
                            string unitSize = unitMatch.Success ? unitMatch.Value.ToUpper().Replace(" ", "") : "1 Unit";

                            // Resolve Brand
                            string brandName = "Generic";
                            foreach (var b in RecognizedBrands)
                            {
                                if (cleanName.IndexOf(b, StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    brandName = ToTitleCase(b);
                                    break;
                                }
                            }

                            string brandKey = brandName.ToUpper();
                            if (!brandMap.TryGetValue(brandKey, out int brandId))
                            {
                                var newBrand = new Brand { Name = brandName };
                                _db.Brands.Add(newBrand);
                                await _db.SaveChangesAsync();
                                brandId = newBrand.Id;
                                brandMap[brandKey] = brandId;
                                newBrandsCount++;
                            }

                            // Resolve Category
                            int categoryId = ResolveCategoryId(cleanName, categoryMap, defaultCatId);

                            var master = new MasterProduct
                            {
                                Name = cleanName,
                                Barcode = barcode,
                                CategoryId = categoryId,
                                BrandId = brandId,
                                UnitSize = unitSize,
                                SuggestedMrp = mrp > 0 ? mrp : null,
                                Description = $"{cleanName} - Verified Master FMCG item.",
                                IsApprovedByAdmin = true,
                                CreatedAt = DateTime.UtcNow
                            };

                            batchToInsert.Add(master);
                            if (!string.IsNullOrEmpty(barcode)) existingBarcodes.Add(barcode);

                            // Flush in batches of 500
                            if (batchToInsert.Count >= 500)
                            {
                                await _db.MasterProducts.AddRangeAsync(batchToInsert);
                                await _db.SaveChangesAsync();
                                importedCount += batchToInsert.Count;
                                batchToInsert.Clear();
                            }
                        }
                    }

                    // Flush remaining items
                    if (batchToInsert.Count > 0)
                    {
                        await _db.MasterProducts.AddRangeAsync(batchToInsert);
                        await _db.SaveChangesAsync();
                        importedCount += batchToInsert.Count;
                        batchToInsert.Clear();
                    }
                }
            }

            sw.Stop();
            _logger.LogInformation("✅ [ExcelCatalogImport] Ingestion finished in {Duration}ms. Imported {Count} master products.",
                sw.ElapsedMilliseconds, importedCount);

            return new CatalogImportResultDto
            {
                Success = true,
                TotalRowsScanned = totalRows,
                TotalMasterProductsImported = importedCount,
                NewBrandsCreated = newBrandsCount,
                NewCategoriesCreated = newCategoriesCount,
                DurationMs = sw.ElapsedMilliseconds,
                Message = $"Successfully imported {importedCount:N0} verified products into Master Catalog in {sw.Elapsed.TotalSeconds:N1}s!"
            };
        }

        public async Task<byte[]> ExportMasterProductsToCsvAsync()
        {
            var masters = await _db.MasterProducts
                .Include(m => m.Brand)
                .Include(m => m.Category)
                .OrderBy(m => m.Name)
                .AsNoTracking()
                .ToListAsync();

            var sb = new StringBuilder();
            sb.AppendLine("Id,Barcode,Name,Brand,Category,UnitSize,SuggestedMrp,ImageUrl,CreatedAt");

            foreach (var m in masters)
            {
                string cleanName = EscapeCsv(m.Name);
                string brand = EscapeCsv(m.Brand?.Name ?? "Generic");
                string category = EscapeCsv(m.Category?.Name ?? "General Grocery");
                string unitSize = EscapeCsv(m.UnitSize ?? "1 Unit");
                string barcode = EscapeCsv(m.Barcode ?? "");
                string imageUrl = EscapeCsv(m.ImageUrl ?? "");
                string mrp = m.SuggestedMrp.HasValue ? m.SuggestedMrp.Value.ToString("0.00") : "";

                sb.AppendLine($"{m.Id},{barcode},{cleanName},{brand},{category},{unitSize},{mrp},{imageUrl},{m.CreatedAt:yyyy-MM-dd HH:mm:ss}");
            }

            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static int ResolveCategoryId(string name, Dictionary<string, int> categoryMap, int defaultId)
        {
            string u = name.ToUpper();
            if (u.Contains("SOAP") || u.Contains("SHAMPOO") || u.Contains("FACEWASH") || u.Contains("CREAM") || u.Contains("LOTION") || (u.Contains("OIL") && u.Contains("HAIR")) || u.Contains("DEO") || u.Contains("TALC") || u.Contains("PERFUME"))
                return categoryMap["PERSONAL CARE & BEAUTY"];
            if (u.Contains("DAL") || u.Contains("RICE") || u.Contains("ATTA") || u.Contains("OIL") || u.Contains("GHEE") || u.Contains("SUGAR") || u.Contains("SALT") || u.Contains("BESAN") || u.Contains("MAIDA") || u.Contains("POHA") || u.Contains("SOOJI"))
                return categoryMap["ATTA, RICE, OILS & STAPLES"];
            if (u.Contains("BISCUIT") || u.Contains("CHIPS") || u.Contains("NAMKEEN") || u.Contains("SNACK") || u.Contains("CHIKKY") || u.Contains("TOAST") || u.Contains("RUSK") || u.Contains("POPCORN") || u.Contains("NOODLES") || u.Contains("PASTA"))
                return categoryMap["SNACKS, BISCUITS & INSTANT FOODS"];
            if (u.Contains("MILK") || u.Contains("BUTTER") || u.Contains("PANEER") || u.Contains("CHEESE") || u.Contains("CURD") || u.Contains("DAIRY"))
                return categoryMap["FRESH DAIRY & REFRIGERATED"];
            if ((u.Contains("POWDER") && (u.Contains("SURF") || u.Contains("WASH") || u.Contains("DETERGENT"))) || u.Contains("HARPIC") || u.Contains("LIZOL") || u.Contains("VIM") || u.Contains("PHENYL") || u.Contains("CLEANER"))
                return categoryMap["CLEANING & HOUSEHOLD ESSENTIALS"];
            if (u.Contains("CHOCOLATE") || u.Contains("CANDY") || u.Contains("SWEET") || u.Contains("TOFFEE") || u.Contains("BAR"))
                return categoryMap["CHOCOLATES & CONFECTIONERY"];
            if (u.Contains("TEA") || u.Contains("COFFEE") || u.Contains("JUICE") || u.Contains("DRINK") || u.Contains("SODA") || u.Contains("SHARBAT"))
                return categoryMap["BEVERAGES, TEA & COFFEE"];
            if (u.Contains("MASALA") || u.Contains("MIRCH") || u.Contains("HALDI") || u.Contains("DHANIYA") || u.Contains("JEERA") || u.Contains("GARAM") || u.Contains("SPICE") || u.Contains("HING"))
                return categoryMap["SPICES, MASALAS & SEASONINGS"];
            if (u.Contains("KAJU") || u.Contains("BADAM") || u.Contains("KISMIS") || u.Contains("PISTA") || u.Contains("DATES") || u.Contains("ANJEER") || u.Contains("WALNUT") || u.Contains("DRY FRUIT"))
                return categoryMap["DRY FRUITS & NUTS"];
            if (u.Contains("BABY") || u.Contains("DIAPER") || u.Contains("CERELAC") || u.Contains("WIPES") || u.Contains("GRIPE"))
                return categoryMap["BABY CARE & ESSENTIALS"];

            return defaultId;
        }

        private static string EscapeCsv(string text)
        {
            if (string.IsNullOrEmpty(text)) return "\"\"";
            if (text.Contains(",") || text.Contains("\"") || text.Contains("\n") || text.Contains("\r"))
            {
                return $"\"{text.Replace("\"", "\"\"")}\"";
            }
            return $"\"{text}\"";
        }

        private static string ToTitleCase(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return text;
            var words = text.ToLower().Split(' ');
            for (int i = 0; i < words.Length; i++)
            {
                if (words[i].Length > 0)
                {
                    words[i] = char.ToUpper(words[i][0]) + words[i].Substring(1);
                }
            }
            return string.Join(" ", words);
        }
    }
}
