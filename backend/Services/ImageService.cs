using Microsoft.AspNetCore.Hosting;

namespace FindIt.Api.Services;

public class ImageService(IWebHostEnvironment env, IConfiguration config, ILogger<ImageService> logger) : IImageService
{
    private static readonly string[] AllowedExtensions = { ".jpg", ".jpeg", ".png", ".webp" };
    private static readonly string[] AllowedContentTypes = { "image/jpeg", "image/png", "image/webp" };
    private const long MaxBytes = 5 * 1024 * 1024; // 5 MB

    public async Task<(bool Success, string? Url, string? Error)> SaveAsync(IFormFile file)
    {
        if (file == null || file.Length == 0)
            return (false, null, "No file provided.");

        if (file.Length > MaxBytes)
            return (false, null, "Image must be 5 MB or smaller.");

        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(ext) || !AllowedContentTypes.Contains(file.ContentType.ToLowerInvariant()))
            return (false, null, "Only JPG, PNG, and WebP images are allowed.");

        // Secure random filename
        var fileName = $"{Guid.NewGuid():N}{ext}";
        var storageProvider = config["ImageStorage:Provider"] ?? "Local";

        if (storageProvider.Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            var uploadDir = Path.Combine(env.ContentRootPath, "wwwroot", "uploads");
            Directory.CreateDirectory(uploadDir);
            var path = Path.Combine(uploadDir, fileName);
            await using var stream = new FileStream(path, FileMode.Create);
            await file.CopyToAsync(stream);
            var baseUrl = config["ImageStorage:BaseUrl"] ?? "/uploads";
            return (true, $"{baseUrl.TrimEnd('/')}/{fileName}", null);
        }

        // Placeholder for cloud (S3 / Azure / Cloudinary) – configure via env
        logger.LogWarning("Cloud image storage provider '{Provider}' not fully implemented. Falling back to local.", storageProvider);
        var fallbackDir = Path.Combine(env.ContentRootPath, "wwwroot", "uploads");
        Directory.CreateDirectory(fallbackDir);
        var fallbackPath = Path.Combine(fallbackDir, fileName);
        await using (var stream = new FileStream(fallbackPath, FileMode.Create))
            await file.CopyToAsync(stream);
        return (true, $"/uploads/{fileName}", null);
    }

    public Task DeleteAsync(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl)) return Task.CompletedTask;
        try
        {
            var fileName = Path.GetFileName(imageUrl);
            var path = Path.Combine(env.ContentRootPath, "wwwroot", "uploads", fileName);
            if (File.Exists(path)) File.Delete(path);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to delete image {Url}", imageUrl);
        }
        return Task.CompletedTask;
    }
}
