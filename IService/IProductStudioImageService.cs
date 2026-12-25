using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace GroCartAPI.IService
{
    public class StudioImageSearchResult
    {
        public string? PrimaryImageUrl { get; set; }
        public List<string> SuggestedImageUrls { get; set; } = new();
        public string Source { get; set; } = "None";
    }

    public interface IProductStudioImageService
    {
        /// <summary>
        /// Automatically resolves, searches online, or transforms a clean e-commerce studio packshot for a product.
        /// Checks Local Cache, Master DB, Live Web Image Search & Retail Catalogs, Open Food Facts,
        /// and falls back to Cloudinary AI background removal, caching results under wwwroot/uploads/products/.
        /// </summary>
        Task<string?> GenerateOrFetchStudioImageAsync(
            string? barcode,
            string productName,
            string? brand,
            byte[]? frontBytes,
            string? frontMime,
            string? uploadedImageUrl,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Searches and resolves the primary studio packshot plus up to 5 candidate product images
        /// based on extracted packaging details (brand, product name, unit size, barcode).
        /// </summary>
        Task<StudioImageSearchResult> ResolveAndSearchStudioImagesAsync(
            string? barcode,
            string productName,
            string? brand,
            string? unitSize,
            byte[]? frontBytes,
            string? frontMime,
            string? uploadedImageUrl,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Searches online product images for a free-text product query and caches verified clean images locally.
        /// </summary>
        Task<List<string>> SearchProductImagesByQueryAsync(
            string query,
            int maxResults = 6,
            CancellationToken cancellationToken = default);
    }
}
