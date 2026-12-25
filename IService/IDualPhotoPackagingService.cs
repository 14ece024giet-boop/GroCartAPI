using System.Threading;
using System.Threading.Tasks;
using GroCartAPI.Models.ProCatBranOrdAddPay.DTO.Product;
using Microsoft.AspNetCore.Http;

namespace GroCartAPI.IService
{
    public interface IDualPhotoPackagingService
    {
        /// <summary>
        /// Saves physical packaging front and optional back photos,
        /// generates genuine storage image URLs, and uses Gemini Vision to extract packaging facts.
        /// Strict rules: Zero hallucination, validate numbers/units, reviewRequired = true.
        /// </summary>
        Task<AiPackagingExtractionDto> ExtractPackagingDetailsAsync(
            string barcode,
            IFormFile frontPhoto,
            IFormFile? backPhoto,
            string requestBaseUrl,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// Same extraction accepting raw byte arrays.
        /// </summary>
        Task<AiPackagingExtractionDto> ExtractPackagingDetailsAsync(
            string barcode,
            byte[] frontBytes,
            string frontMime,
            byte[]? backBytes,
            string? backMime,
            string requestBaseUrl,
            CancellationToken cancellationToken = default);
    }
}

