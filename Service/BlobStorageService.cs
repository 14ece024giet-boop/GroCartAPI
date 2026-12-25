using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using CloudinaryDotNet;
using CloudinaryDotNet.Actions;
using GroCartAPI.IService;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace GroCartAPI.Service
{
    public class BlobStorageService : IBlobStorageService
    {
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _env;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<BlobStorageService> _logger;
        private readonly string? _connectionString;
        private readonly Cloudinary? _cloudinary;

        public BlobStorageService(
            IConfiguration configuration,
            IWebHostEnvironment env,
            IHttpContextAccessor httpContextAccessor,
            IHttpClientFactory httpClientFactory,
            ILogger<BlobStorageService> logger)
        {
            _configuration = configuration;
            _env = env;
            _httpContextAccessor = httpContextAccessor;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
            _connectionString =
                _configuration["AzureBlobStorage:ConnectionString"] ??
                _configuration["AzureBlob:ConnectionString"];

            string? cloudName = _configuration["Cloudinary:CloudName"];
            string? apiKey = _configuration["Cloudinary:ApiKey"];
            string? apiSecret = _configuration["Cloudinary:ApiSecret"];
            if (!string.IsNullOrWhiteSpace(cloudName) &&
                !string.IsNullOrWhiteSpace(apiKey) &&
                !string.IsNullOrWhiteSpace(apiSecret) &&
                !cloudName.Contains("<", StringComparison.Ordinal))
            {
                _cloudinary = new Cloudinary(new Account(cloudName, apiKey, apiSecret));
            }
        }

        private bool HasRealAzureConnection()
        {
            return !string.IsNullOrWhiteSpace(_connectionString)
                && !_connectionString.Contains("YOUR_AZURE_", StringComparison.OrdinalIgnoreCase)
                && !_connectionString.Contains("AccountName=YOUR", StringComparison.OrdinalIgnoreCase)
                && !_connectionString.Contains("<your_connection_string>", StringComparison.OrdinalIgnoreCase)
                && !_connectionString.Contains("<prod_azure_storage_connection_string>", StringComparison.OrdinalIgnoreCase);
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

        public async Task<string?> DownloadAndUploadFromUrlAsync(string imageUrl, string containerName = "products")
        {
            if (string.IsNullOrWhiteSpace(imageUrl))
                return null;

            // If already on our own blob or CDN, return as-is
            if (imageUrl.Contains(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase) ||
                imageUrl.Contains("cloudinary.com", StringComparison.OrdinalIgnoreCase))
                return imageUrl;

            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

            if (imageUrl.Contains("/uploads/products/"))
            {
                var fileName = Path.GetFileName(imageUrl.Split('?')[0]);
                var localCheckPath = Path.Combine(webRoot, "uploads", "products", fileName);
                if (File.Exists(localCheckPath))
                {
                    return imageUrl;
                }
            }

            // If URL points to an unresolvable private IP and doesn't exist on disk, reject it
            if (imageUrl.StartsWith("http://10.") || imageUrl.StartsWith("http://192.168.") || imageUrl.StartsWith("http://localhost"))
            {
                var localPath = Regex.Replace(imageUrl, @"^https?://[^/]+", "");
                var fullLocalPath = Path.Combine(webRoot, localPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(fullLocalPath))
                {
                    return imageUrl;
                }
                return null; // Not found on disk, so reject so caller falls back
            }

            if (!Uri.IsWellFormedUriString(imageUrl, UriKind.Absolute))
                return null;

            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(6);
                client.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

                using var response = await client.GetAsync(imageUrl);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("Failed to download image from {Url}: Status {Status}", imageUrl, response.StatusCode);
                    return null;
                }

                var contentType = response.Content.Headers.ContentType?.MediaType ?? "image/jpeg";
                string ext = ".jpg";
                if (contentType.Contains("png")) ext = ".png";
                else if (contentType.Contains("webp")) ext = ".webp";
                else if (contentType.Contains("gif")) ext = ".gif";

                var uniqueFileName = $"{Guid.NewGuid():N}{ext}";
                using var memoryStream = new MemoryStream();
                await response.Content.CopyToAsync(memoryStream);
                memoryStream.Position = 0;

                return await UploadStreamAsync(memoryStream, uniqueFileName, contentType, containerName);
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Error downloading image from {Url}: {Message}", imageUrl, ex.Message);
                return null;
            }
        }

        public async Task<string> UploadStreamAsync(Stream stream, string fileName, string contentType, string containerName = "products")
        {
            // 1. Priority 1: Azure Blob Storage (when real ConnectionString is configured)
            if (HasRealAzureConnection())
            {
                try
                {
                    var blobServiceClient = new BlobServiceClient(_connectionString);
                    var containerClient = blobServiceClient.GetBlobContainerClient(containerName.ToLowerInvariant());
                    await containerClient.CreateIfNotExistsAsync(PublicAccessType.Blob);

                    var blobClient = containerClient.GetBlobClient(fileName);
                    var blobHttpHeaders = new BlobHttpHeaders { ContentType = contentType };

                    stream.Position = 0;
                    await blobClient.UploadAsync(stream, new BlobUploadOptions { HttpHeaders = blobHttpHeaders });
                    _logger.LogInformation("Successfully uploaded {FileName} to Azure Blob Container {ContainerName}", fileName, containerName);

                    return blobClient.Uri.ToString();
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to upload to Azure Blob Storage. Falling back to Cloudinary/local.");
                }
            }

            // 2. Priority 2: Cloudinary CDN (active until shifting to Azure Blob)
            if (_cloudinary != null)
            {
                try
                {
                    stream.Position = 0;
                    string cleanPublicId = Path.GetFileNameWithoutExtension(fileName);
                    var uploadParams = new ImageUploadParams
                    {
                        File = new FileDescription(fileName, stream),
                        Folder = $"grocart/{containerName.ToLowerInvariant()}",
                        PublicId = cleanPublicId,
                        Overwrite = true
                    };

                    var uploadResult = await _cloudinary.UploadAsync(uploadParams);
                    if (uploadResult?.SecureUrl != null)
                    {
                        _logger.LogInformation("Uploaded {FileName} to Cloudinary folder grocart/{ContainerName}", fileName, containerName);
                        return uploadResult.SecureUrl.ToString();
                    }
                    _logger.LogWarning("Cloudinary upload returned empty SecureUrl for {FileName}: {Err}", fileName, uploadResult?.Error?.Message);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to upload {FileName} to Cloudinary. Falling back to local storage.", fileName);
                }
            }

            // 3. Graceful Fallback: Local wwwroot Static Storage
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

            _logger.LogInformation("Saved image to local storage at {FilePath} with URL {Url}", filePath, localUrl);
            return localUrl;
        }

        public async Task<bool> DeleteBlobAsync(string blobUrl, string containerName = "products")
        {
            if (string.IsNullOrWhiteSpace(blobUrl)) return false;

            if (HasRealAzureConnection() && blobUrl.Contains(".blob.core.windows.net", StringComparison.OrdinalIgnoreCase))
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
