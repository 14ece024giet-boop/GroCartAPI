using Microsoft.AspNetCore.Http;

namespace GroCartAPI.IService
{
    public interface IBlobStorageService
    {
        /// <summary>
        /// Uploads an image file to Azure Blob Storage container (or local storage fallback) and returns the public CDN URL.
        /// </summary>
        Task<string> UploadImageAsync(IFormFile file, string containerName = "products");

        /// <summary>
        /// Uploads a stream of bytes with specified file name to Azure Blob Storage and returns public CDN URL.
        /// </summary>
        Task<string> UploadStreamAsync(Stream stream, string fileName, string contentType, string containerName = "products");

        /// <summary>
        /// Deletes a blob given its full URL.
        /// </summary>
        Task<bool> DeleteBlobAsync(string blobUrl, string containerName = "products");
    }
}
