using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Xml;
using GroCartAPI.Database;
using GroCartAPI.IService;
using GroCartAPI.Models.ProCatBranOrdAddPay;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace GroCartAPI.Service
{
    public class AdminCatalogCurationService : IAdminCatalogCurationService
    {
        private readonly ApplicationDbContext _db;
        private readonly ISaiSupermarketCatalogService _saiCatalogService;
        private readonly IBwgCatalogService _bwgCatalogService;
        private readonly IOpenFoodFactsService _openFoodFactsService;
        private readonly IAiProductCatalogService _aiCatalogService;
        private readonly IBlobStorageService _blobStorageService;
        private readonly ILogger<AdminCatalogCurationService> _logger;

        public AdminCatalogCurationService(
            ApplicationDbContext db,
            ISaiSupermarketCatalogService saiCatalogService,
            IBwgCatalogService bwgCatalogService,
            IOpenFoodFactsService openFoodFactsService,
            IAiProductCatalogService aiCatalogService,
            IBlobStorageService blobStorageService,
            ILogger<AdminCatalogCurationService> logger)
        {
            _db = db;
            _saiCatalogService = saiCatalogService;
            _bwgCatalogService = bwgCatalogService;
            _openFoodFactsService = openFoodFactsService;
            _aiCatalogService = aiCatalogService;
            _blobStorageService = blobStorageService;
            _logger = logger;
        }

        public async Task<StageExcelResultDto> StageLocalExcelFileAsync(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
            {
                return new StageExcelResultDto
                {
                    Success = false,
                    Message = $"File not found at '{filePath}'."
                };
            }

            using var stream = File.OpenRead(filePath);
            return await StageExcelCatalogAsync(stream);
        }

        public async Task<StageExcelResultDto> StageExcelCatalogAsync(Stream fileStream)
        {
            _logger.LogInformation("🚀 [Staging] Parsing Excel into StagedProducts queue...");

            var existingBarcodes = (await _db.MasterProducts
                .Where(m => !string.IsNullOrEmpty(m.Barcode))
                .Select(m => m.Barcode!)
                .ToListAsync())
                .ToHashSet();

            var existingStagedBarcodes = (await _db.StagedProducts
                .Where(s => !string.IsNullOrEmpty(s.Barcode))
                .Select(s => s.Barcode!)
                .ToListAsync())
                .ToHashSet();

            int totalRows = 0;
            int totalStaged = 0;
            int skippedExisting = 0;
            var batchToInsert = new List<StagedProduct>();

            using (var zip = new ZipArchive(fileStream, ZipArchiveMode.Read, leaveOpen: true))
            {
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

                var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
                if (sheetEntry == null)
                {
                    return new StageExcelResultDto { Success = false, Message = "Invalid Excel workbook: sheet1.xml missing." };
                }

                using var ws = sheetEntry.Open();
                using var r = XmlReader.Create(ws);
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

                        string colB = "", colQ = "", colK = "", colI = "";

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
                            else if (cellRef.StartsWith("I")) colI = rawVal.Trim();
                        }

                        if (string.IsNullOrWhiteSpace(colB)) continue;

                        string rawName = colB.Trim();
                        string? barcode = !string.IsNullOrWhiteSpace(colQ) ? colQ.TrimStart('+').Trim() : null;
                        decimal mrp = 0;
                        decimal.TryParse(colK, out mrp);
                        decimal cost = 0;
                        decimal.TryParse(colI, out cost);

                        if (!string.IsNullOrEmpty(barcode) && (existingBarcodes.Contains(barcode) || existingStagedBarcodes.Contains(barcode)))
                        {
                            skippedExisting++;
                            continue;
                        }

                        var staged = new StagedProduct
                        {
                            RawName = rawName,
                            Barcode = barcode,
                            SuggestedMrp = mrp > 0 ? mrp : null,
                            CostPrice = cost > 0 ? cost : null,
                            RowNumber = rowNum,
                            Status = "Pending",
                            CreatedAt = DateTime.UtcNow
                        };

                        batchToInsert.Add(staged);
                        if (!string.IsNullOrEmpty(barcode)) existingStagedBarcodes.Add(barcode);

                        if (batchToInsert.Count >= 500)
                        {
                            await _db.StagedProducts.AddRangeAsync(batchToInsert);
                            await _db.SaveChangesAsync();
                            totalStaged += batchToInsert.Count;
                            batchToInsert.Clear();
                        }
                    }
                }

                if (batchToInsert.Count > 0)
                {
                    await _db.StagedProducts.AddRangeAsync(batchToInsert);
                    await _db.SaveChangesAsync();
                    totalStaged += batchToInsert.Count;
                    batchToInsert.Clear();
                }
            }

            _logger.LogInformation("✅ [Staging Complete] Scanned {Total} rows. Staged {Staged} items for review.", totalRows, totalStaged);

            return new StageExcelResultDto
            {
                Success = true,
                TotalRowsScanned = totalRows,
                TotalStaged = totalStaged,
                SkippedExistingMaster = skippedExisting,
                Message = $"Staged {totalStaged:N0} products for interactive review ({skippedExisting:N0} already verified)."
            };
        }

        public async Task<StagingQueueSummaryDto> GetStagingQueueSummaryAsync()
        {
            var totalPending = await _db.StagedProducts.AsNoTracking().CountAsync(s => s.Status == "Pending");
            var totalEnriched = await _db.StagedProducts.AsNoTracking().CountAsync(s => s.Status == "Enriched");
            var totalApproved = await _db.StagedProducts.AsNoTracking().CountAsync(s => s.Status == "Approved");
            var totalSkipped = await _db.StagedProducts.AsNoTracking().CountAsync(s => s.Status == "Skipped");
            var totalMaster = await _db.MasterProducts.AsNoTracking().CountAsync();

            var recent = await _db.StagedProducts
                .AsNoTracking()
                .Where(s => s.Status == "Pending" || s.Status == "Enriched")
                .OrderBy(s => s.Id)
                .Take(15)
                .Select(s => new StagedItemDto
                {
                    Id = s.Id,
                    RowNumber = s.RowNumber,
                    RawName = s.RawName,
                    Barcode = s.Barcode,
                    ResolvedTitle = s.ResolvedTitle,
                    BrandName = s.BrandName,
                    CategoryName = s.CategoryName,
                    UnitSize = s.UnitSize,
                    SuggestedMrp = s.SuggestedMrp,
                    CostPrice = s.CostPrice,
                    ImageUrl = s.ImageUrl,
                    Description = s.Description,
                    Source = s.Source,
                    Status = s.Status
                })
                .ToListAsync();

            return new StagingQueueSummaryDto
            {
                TotalPending = totalPending,
                TotalEnriched = totalEnriched,
                TotalApproved = totalApproved,
                TotalSkipped = totalSkipped,
                TotalMasterCatalog = totalMaster,
                RecentItems = recent
            };
        }

        public async Task<StagedItemDto?> GetNextPendingItemAsync()
        {
            // First check if any item is already enriched and awaiting final review
            var item = await _db.StagedProducts
                .AsNoTracking()
                .Where(s => s.Status == "Enriched")
                .OrderBy(s => s.RowNumber)
                .OrderBy(s => s.Id)
                .FirstOrDefaultAsync();

            // If none enriched, grab the first pending item and enrich it live
            if (item == null)
            {
                item = await _db.StagedProducts
                    .AsNoTracking()
                    .Where(s => s.Status == "Pending")
                    .OrderBy(s => s.RowNumber)
                    .OrderBy(s => s.Id)
                    .FirstOrDefaultAsync();

                if (item != null)
                {
                    return await EnrichStagedItemAsync(item.Id);
                }
            }

            if (item == null) return null;

            return new StagedItemDto
            {
                Id = item.Id,
                RowNumber = item.RowNumber,
                RawName = item.RawName,
                Barcode = item.Barcode,
                ResolvedTitle = item.ResolvedTitle ?? item.RawName,
                BrandName = item.BrandName ?? "Generic",
                CategoryName = item.CategoryName ?? "General Grocery",
                UnitSize = item.UnitSize ?? "1 Unit",
                SuggestedMrp = item.SuggestedMrp,
                CostPrice = item.CostPrice,
                ImageUrl = item.ImageUrl,
                Description = item.Description,
                Source = item.Source ?? "Staging Queue",
                Status = item.Status
            };
        }

        public async Task<StagedItemDto?> EnrichStagedItemAsync(int stagedId)
        {
            var staged = await _db.StagedProducts.FindAsync(stagedId);
            if (staged == null) return null;

            string query = !string.IsNullOrWhiteSpace(staged.Barcode) ? staged.Barcode : staged.RawName;
            _logger.LogInformation("🔍 [Enrich Staged Item #{Id}] Querying BWG / OFF / AI for '{Query}'...", stagedId, query);

            string resolvedTitle = staged.RawName;
            string brand = "Generic";
            string category = "General Grocery";
            string unitSize = "1 Unit";
            decimal mrp = staged.SuggestedMrp ?? 0;
            string? imageUrl = null;
            string? description = null;
            string source = "Excel Raw";

            // 🌟 Direct AI Resolution: Gemini 3.6 Flash Indian FMCG AI (Blinkit, BigBasket, JioMart Standards) + Studio Packshot
            try
            {
                string searchPrompt = !string.IsNullOrWhiteSpace(staged.Barcode)
                    ? $"{staged.RawName} (Barcode: {staged.Barcode})"
                    : staged.RawName;

                var aiMatch = await _aiCatalogService.FindProductImageAndDetailsAsync(searchPrompt);
                if (aiMatch != null && aiMatch.Success && !string.IsNullOrWhiteSpace(aiMatch.Title))
                {
                    resolvedTitle = aiMatch.Title;
                    brand = aiMatch.Brand;
                    category = aiMatch.Category;
                    unitSize = aiMatch.UnitSize;
                    if (aiMatch.EstimatedMrp > 0) mrp = aiMatch.EstimatedMrp;
                    description = aiMatch.Description;
                    imageUrl = aiMatch.ImageUrl;
                    source = "Gemini 3.6 Flash Indian FMCG AI";
                }

                // If image is still missing, resolve studio packshot
                if (string.IsNullOrWhiteSpace(imageUrl))
                {
                    string? studioImg = await _aiCatalogService.FindStudioPackshotUrlAsync(brand, resolvedTitle, unitSize);
                    if (!string.IsNullOrWhiteSpace(studioImg))
                    {
                        imageUrl = studioImg;
                    }
                }
            }
            catch (Exception aiEx)
            {
                _logger.LogWarning("AI enrichment notice: {Message}", aiEx.Message);
            }

            // 🌟 Tier 4: Gemini 3.6 Flash Indian FMCG AI (Blinkit, BigBasket, JioMart, DMart Standards)
            if (string.IsNullOrWhiteSpace(imageUrl) || source == "Excel Raw")
            {
                try
                {
                    string searchPrompt = !string.IsNullOrWhiteSpace(staged.Barcode)
                        ? $"{staged.RawName} (Barcode: {staged.Barcode})"
                        : staged.RawName;

                    var aiMatch = await _aiCatalogService.FindProductImageAndDetailsAsync(searchPrompt);
                    if (aiMatch != null && aiMatch.Success && !string.IsNullOrWhiteSpace(aiMatch.Title))
                    {
                        if (source == "Excel Raw")
                        {
                            resolvedTitle = aiMatch.Title;
                            brand = aiMatch.Brand;
                            category = aiMatch.Category;
                            unitSize = aiMatch.UnitSize;
                            if (aiMatch.EstimatedMrp > 0) mrp = aiMatch.EstimatedMrp;
                            description = aiMatch.Description;
                        }
                        if (string.IsNullOrWhiteSpace(imageUrl) && !string.IsNullOrWhiteSpace(aiMatch.ImageUrl))
                        {
                            imageUrl = aiMatch.ImageUrl;
                        }
                        source = "Gemini 3.6 Flash Indian FMCG AI";
                    }
                }
                catch (Exception aiEx)
                {
                    _logger.LogWarning("AI enrichment notice: {Message}", aiEx.Message);
                }
            }

            // ☁️ Auto-upload image to Cloud Storage
            if (!string.IsNullOrWhiteSpace(imageUrl))
            {
                try
                {
                    var cloudUrl = await _blobStorageService.DownloadAndUploadFromUrlAsync(imageUrl);
                    if (!string.IsNullOrWhiteSpace(cloudUrl))
                    {
                        imageUrl = cloudUrl;
                    }
                }
                catch (Exception imgEx)
                {
                    _logger.LogWarning("Image cloud upload notice: {Message}", imgEx.Message);
                }
            }

            // Persist Enriched Data back to Staging Table
            staged.ResolvedTitle = resolvedTitle;
            staged.BrandName = brand;
            staged.CategoryName = category;
            staged.UnitSize = unitSize;
            if (mrp > 0) staged.SuggestedMrp = mrp;
            staged.ImageUrl = imageUrl;
            staged.Description = description ?? $"{resolvedTitle} - Verified FMCG pack.";
            staged.Source = source;
            staged.Status = "Enriched";
            staged.EnrichedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync();

            return new StagedItemDto
            {
                Id = staged.Id,
                RowNumber = staged.RowNumber,
                RawName = staged.RawName,
                Barcode = staged.Barcode,
                ResolvedTitle = staged.ResolvedTitle,
                BrandName = staged.BrandName,
                CategoryName = staged.CategoryName,
                UnitSize = staged.UnitSize,
                SuggestedMrp = staged.SuggestedMrp,
                CostPrice = staged.CostPrice,
                ImageUrl = staged.ImageUrl,
                Description = staged.Description,
                Source = staged.Source,
                Status = staged.Status
            };
        }

        public async Task<StagedItemApprovalResultDto> ApproveStagedItemAsync(int stagedId, ApproveStagedItemRequestDto dto)
        {
            var staged = await _db.StagedProducts.FindAsync(stagedId);
            if (staged == null)
            {
                return new StagedItemApprovalResultDto { Success = false, Message = "Staged item not found." };
            }

            string title = dto.Title?.Trim() ?? staged.ResolvedTitle ?? staged.RawName;
            string? barcode = dto.Barcode?.Trim() ?? staged.Barcode;
            string brandName = dto.BrandName?.Trim() ?? staged.BrandName ?? "Generic";
            string categoryName = dto.CategoryName?.Trim() ?? staged.CategoryName ?? "General Grocery";
            string unitSize = dto.UnitSize?.Trim() ?? staged.UnitSize ?? "1 Unit";
            decimal? mrp = dto.SuggestedMrp ?? staged.SuggestedMrp;
            string? imageUrl = dto.ImageUrl?.Trim() ?? staged.ImageUrl;
            string? description = dto.Description?.Trim() ?? staged.Description;

            // 1. Resolve or Create Brand
            var brand = await _db.Brands.FirstOrDefaultAsync(b => b.Name.ToLower() == brandName.ToLower());
            if (brand == null)
            {
                brand = new Brand { Name = brandName };
                _db.Brands.Add(brand);
                await _db.SaveChangesAsync();
            }

            // 2. Resolve or Create Category
            var category = await _db.Categories.FirstOrDefaultAsync(c => c.Name.ToLower() == categoryName.ToLower());
            if (category == null)
            {
                category = new Category
                {
                    Name = categoryName,
                    MinMarginPercent = 10m,
                    TargetMarginPercent = 15m,
                    HighMarginPercent = 20m,
                    ProfileType = CategoryProfileType.DefaultGeneralFMCG
                };
                _db.Categories.Add(category);
                await _db.SaveChangesAsync();
            }

            // 3. Create or Update MasterProduct
            MasterProduct? master = null;
            if (!string.IsNullOrWhiteSpace(barcode))
            {
                master = await _db.MasterProducts.FirstOrDefaultAsync(m => m.Barcode == barcode);
            }

            if (master == null)
            {
                master = new MasterProduct
                {
                    Name = title,
                    Barcode = barcode,
                    BrandId = brand.Id,
                    CategoryId = category.Id,
                    UnitSize = unitSize,
                    SuggestedMrp = mrp,
                    ImageUrl = imageUrl,
                    Description = description ?? $"{title} - Verified Master Catalog item.",
                    IsApprovedByAdmin = true,
                    CreatedAt = DateTime.UtcNow
                };
                _db.MasterProducts.Add(master);
            }
            else
            {
                master.Name = title;
                master.BrandId = brand.Id;
                master.CategoryId = category.Id;
                master.UnitSize = unitSize;
                if (mrp.HasValue && mrp.Value > 0) master.SuggestedMrp = mrp.Value;
                if (!string.IsNullOrWhiteSpace(imageUrl)) master.ImageUrl = imageUrl;
                if (!string.IsNullOrWhiteSpace(description)) master.Description = description;
                master.IsApprovedByAdmin = true;
            }

            await _db.SaveChangesAsync();

            // 4. Mark Staged Item as Approved
            staged.Status = "Approved";
            staged.MasterProductId = master.Id;
            staged.ApprovedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            _logger.LogInformation("🎉 [Approved & Added to Master DB] '{Title}' (MasterProductId: {Id})", master.Name, master.Id);

            // 5. Automatically load the NEXT pending item in queue!
            var nextItem = await GetNextPendingItemAsync();

            return new StagedItemApprovalResultDto
            {
                Success = true,
                MasterProductId = master.Id,
                Message = $"'{title}' approved & added to Master Catalog!",
                NextItem = nextItem
            };
        }

        public async Task<StagedItemDto?> SkipStagedItemAsync(int stagedId)
        {
            var staged = await _db.StagedProducts.FindAsync(stagedId);
            if (staged != null)
            {
                staged.Status = "Skipped";
                await _db.SaveChangesAsync();
            }

            return await GetNextPendingItemAsync();
        }

        public async Task<int> PreEnrichNextBatchAsync(int batchSize = 10)
        {
            var pendingList = await _db.StagedProducts
                .Where(s => s.Status == "Pending")
                .OrderBy(s => s.RowNumber)
                .Take(batchSize)
                .ToListAsync();

            int enriched = 0;
            foreach (var item in pendingList)
            {
                try
                {
                    await EnrichStagedItemAsync(item.Id);
                    enriched++;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning("Error pre-enriching item #{Id}: {Message}", item.Id, ex.Message);
                }
            }

            return enriched;
        }
    }
}

