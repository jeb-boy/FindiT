namespace FindIt.Api.Services;

public interface IImageService
{
    Task<(bool Success, string? Url, string? Error)> SaveAsync(IFormFile file);
    Task DeleteAsync(string? imageUrl);
}
