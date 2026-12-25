using System.IO;
using System.Threading.Tasks;
using System.Collections.Generic;

namespace GroCartAPI.Service
{
    public interface IAdminCatalogCurationService
    {
        Task<StageExcelResultDto> StageExcelCatalogAsync(Stream fileStream);
        Task<StageExcelResultDto> StageLocalExcelFileAsync(string filePath);
        Task<StagingQueueSummaryDto> GetStagingQueueSummaryAsync();
        Task<StagedItemDto?> GetNextPendingItemAsync();
        Task<StagedItemDto?> EnrichStagedItemAsync(int stagedId);
        Task<StagedItemApprovalResultDto> ApproveStagedItemAsync(int stagedId, ApproveStagedItemRequestDto dto);
        Task<StagedItemDto?> SkipStagedItemAsync(int stagedId);
        Task<int> PreEnrichNextBatchAsync(int batchSize = 10);
    }

    public class StageExcelResultDto
    {
        public bool Success { get; set; }
        public int TotalRowsScanned { get; set; }
        public int TotalStaged { get; set; }
        public int SkippedExistingMaster { get; set; }
        public string Message { get; set; } = string.Empty;
    }

    public class StagingQueueSummaryDto
    {
        public int TotalPending { get; set; }
        public int TotalEnriched { get; set; }
        public int TotalApproved { get; set; }
        public int TotalSkipped { get; set; }
        public int TotalMasterCatalog { get; set; }
        public List<StagedItemDto> RecentItems { get; set; } = new();
    }

    public class StagedItemDto
    {
        public int Id { get; set; }
        public int RowNumber { get; set; }
        public string RawName { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public string? ResolvedTitle { get; set; }
        public string? BrandName { get; set; }
        public string? CategoryName { get; set; }
        public string? UnitSize { get; set; }
        public decimal? SuggestedMrp { get; set; }
        public decimal? CostPrice { get; set; }
        public string? ImageUrl { get; set; }
        public string? Description { get; set; }
        public string? Source { get; set; }
        public string Status { get; set; } = "Pending";
    }

    public class ApproveStagedItemRequestDto
    {
        public string? Title { get; set; }
        public string? Barcode { get; set; }
        public string? BrandName { get; set; }
        public string? CategoryName { get; set; }
        public string? UnitSize { get; set; }
        public decimal? SuggestedMrp { get; set; }
        public string? ImageUrl { get; set; }
        public string? Description { get; set; }
    }

    public class StagedItemApprovalResultDto
    {
        public bool Success { get; set; }
        public int MasterProductId { get; set; }
        public string Message { get; set; } = string.Empty;
        public StagedItemDto? NextItem { get; set; }
    }
}

