using FindIt.Api.Data;
using FindIt.Api.DTOs;
using FindIt.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Api.Services;

public class ItemService(FindItDbContext db) : IItemService
{
    public async Task<(List<Item> Items, int Total)> GetAllAsync(string? search, ItemType? type, ItemStatus? status, int? categoryId, string? location, int page, int pageSize, string? sort)
    {
        var query = db.Items.Include(x => x.Category).AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(x => x.Title.ToLower().Contains(term) ||
                                     x.Description.ToLower().Contains(term) ||
                                     x.Location.ToLower().Contains(term));
        }
        if (type.HasValue) query = query.Where(x => x.Type == type.Value);
        if (status.HasValue) query = query.Where(x => x.Status == status.Value);
        if (categoryId.HasValue) query = query.Where(x => x.CategoryId == categoryId.Value);
        if (!string.IsNullOrWhiteSpace(location))
            query = query.Where(x => x.Location.ToLower().Contains(location.Trim().ToLower()));

        var total = await query.CountAsync();

        query = sort?.ToLower() switch
        {
            "oldest" => query.OrderBy(x => x.CreatedAt),
            "title" => query.OrderBy(x => x.Title),
            _ => query.OrderByDescending(x => x.CreatedAt)
        };

        var items = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return (items, total);
    }

    public Task<Item?> GetByIdAsync(int id) =>
        db.Items.Include(x => x.Category).Include(x => x.Claims).FirstOrDefaultAsync(x => x.Id == id);

    public async Task<Item> CreateAsync(CreateItemRequest request, int? reporterId)
    {
        if (!await db.Categories.AnyAsync(x => x.Id == request.CategoryId))
            throw new ArgumentException("The selected category does not exist.");

        var item = new Item
        {
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Type = request.Type,
            Location = request.Location.Trim(),
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            DateOccurred = request.DateOccurred,
            CategoryId = request.CategoryId,
            ReporterId = reporterId,
            ReporterName = request.ReporterName.Trim(),
            ReporterEmail = request.ReporterEmail.Trim().ToLowerInvariant(),
            ContactInfo = request.ContactInfo?.Trim(),
            ImageUrl = request.ImageUrl,
            Status = ItemStatus.Pending
        };
        db.Items.Add(item);
        await db.SaveChangesAsync();
        return (await GetByIdAsync(item.Id))!;
    }

    public async Task<Item?> UpdateAsync(int id, CreateItemRequest request, int userId, bool isAdmin)
    {
        var item = await db.Items.FindAsync(id);
        if (item is null) return null;
        if (!isAdmin && item.ReporterId != userId)
            throw new UnauthorizedAccessException("You can only edit your own reports.");

        if (!await db.Categories.AnyAsync(x => x.Id == request.CategoryId))
            throw new ArgumentException("Invalid category.");

        item.Title = request.Title.Trim();
        item.Description = request.Description.Trim();
        item.Type = request.Type;
        item.Location = request.Location.Trim();
        item.Latitude = request.Latitude;
        item.Longitude = request.Longitude;
        item.DateOccurred = request.DateOccurred;
        item.CategoryId = request.CategoryId;
        item.ContactInfo = request.ContactInfo?.Trim();
        if (!string.IsNullOrWhiteSpace(request.ImageUrl)) item.ImageUrl = request.ImageUrl;
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();
        return await GetByIdAsync(id);
    }

    public async Task<bool> DeleteAsync(int id, int userId, bool isAdmin)
    {
        var item = await db.Items.FindAsync(id);
        if (item is null) return false;
        if (!isAdmin && item.ReporterId != userId)
            throw new UnauthorizedAccessException("You can only delete your own reports.");
        db.Items.Remove(item);
        await db.SaveChangesAsync();
        return true;
    }
}
