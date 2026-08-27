using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using GroCartAPI.IService;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GroCartAPI.Service
{
    public class BlobStorageService : IBlobStorageService
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _env;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ILogger<BlobStorageService> _logger;
        private readonly string? _connectionString;

        public BlobStorageService(
            IConfiguration configuration,
            IWebHostEnvironment env,
            IHttpContextAccessor httpContextAccessor,
            ILogger<BlobStorageService> logger)
        {
            _configuration = configuration;
            _env = env;
            _httpContextAccessor = httpContextAccessor;
            _logger = logger;
            _connectionString = _configuration["AzureBlobStorage:ConnectionString"];
        }

        public async Task<string> UploadImageAsync(IFormFile file, string containerName = "products")
        {
            if (file == null || file.Length == 0)
                throw new ArgumentException("Invalid file provided for upload.");

            var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
            var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".webp", ".gif" };
            if (!allowedExtensions.Contains(fileExtension))
                throw new InvalidOperationException("Invalid image format. Allowed formats: JPG, PNG, WEBP, GIF.");

            var uniqueFileName = $"{Guid.NewGuid():N}{fileExtension}";
            using var stream = file.OpenReadStream();

            return await UploadStreamAsync(stream, uniqueFileName, file.ContentType, containerName);
        }

        public async Task<string> UploadStreamAsync(Stream stream, string fileName, string contentType, string containerName = "products")
        {
            // 1. Try Azure Blob Storage if real Connection String is available
            bool isRealAzureConnection = !string.IsNullOrWhiteSpace(_connectionString) 
                && !_connectionString.Contains("YOUR_AZURE_") 
                && !_connectionString.Contains("AccountName=YOUR");

            if (isRealAzureConnection)
            {
                try
                {
                    var blobServiceClient = new BlobServiceClient(_connectionString);
                    var containerClient = blobServiceClient.GetBlobContainerClient(containerName.ToLowerInvariant());
                    await containerClient.CreateIfNotExistsAsync(PublicAccessType.Blob);

                    var blobClient = containerClient.GetBlobClient(fileName);
                    var blobHttpHeaders = new BlobHttpHeaders { ContentType = contentType };

                    await blobClient.UploadAsync(stream, new BlobUploadOptions { HttpHeaders = blobHttpHeaders });
                    _logger.LogInformation("Successfully uploaded {FileName} to Azure Blob Container {ContainerName}", fileName, containerName);

                    return blobClient.Uri.ToString();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to upload to Azure Blob Storage. Falling back to local storage.");
                }
            }

            // 2. Graceful Fallback: Local wwwroot Static Storage
            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var uploadsFolder = Path.Combine(webRoot, "uploads", containerName);
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var filePath = Path.Combine(uploadsFolder, fileName);
            stream.Position = 0;
            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await stream.CopyToAsync(fileStream);
            }

            var request = _httpContextAccessor.HttpContext?.Request;
            var baseUrl = request != null ? $"{request.Scheme}://{request.Host}" : "http://localhost:5000";
            var localUrl = $"{baseUrl}/uploads/{containerName}/{fileName}";

            _logger.LogInformation("Saved image locally to {FilePath} with URL {Url}", filePath, localUrl);
            return localUrl;
        }

        public async Task<bool> DeleteBlobAsync(string blobUrl, string containerName = "products")
        {
            if (string.IsNullOrWhiteSpace(blobUrl)) return false;

            bool isRealAzureConnection = !string.IsNullOrWhiteSpace(_connectionString) 
                && !_connectionString.Contains("YOUR_AZURE_") 
                && !_connectionString.Contains("AccountName=YOUR");

            if (isRealAzureConnection)
            {
                try
                {
                    var uri = new Uri(blobUrl);
                    var fileName = Path.GetFileName(uri.LocalPath);

                    var blobServiceClient = new BlobServiceClient(_connectionString);
                    var containerClient = blobServiceClient.GetBlobContainerClient(containerName.ToLowerInvariant());
                    var blobClient = containerClient.GetBlobClient(fileName);

                    var result = await blobClient.DeleteIfExistsAsync();
                    return result.Value;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to delete from Azure Blob Storage: {Url}", blobUrl);
                }
            }

            return false;
        }
    }
}
