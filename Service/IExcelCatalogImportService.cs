using System.IO;
using System.Threading.Tasks;

namespace GroCartAPI.Service
{
    public interface IExcelCatalogImportService
    {
        Task<CatalogImportResultDto> ImportMasterProductsFromExcelAsync(Stream fileStream);
        Task<byte[]> ExportMasterProductsToCsvAsync();
    }

    public class CatalogImportResultDto
    {
        public bool Success { get; set; }
        public int TotalRowsScanned { get; set; }
        public int TotalMasterProductsImported { get; set; }
        public int NewBrandsCreated { get; set; }
        public int NewCategoriesCreated { get; set; }
        public long DurationMs { get; set; }
        public string Message { get; set; } = string.Empty;
    }
}

