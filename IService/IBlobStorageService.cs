namespace GroCartAPI.IService
{
    public interface IBlobStorageService
    {
        Task<string> UploadImageAsync(IFormFile file);
        Task DeleteImageAsync(string blobName); // Optional, if needed
    }
}
