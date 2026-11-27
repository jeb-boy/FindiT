using FindIt.Api.DTOs;
using FindIt.Api.Models;

namespace FindIt.Api.Services;

public interface IItemService
{
    Task<(List<Item> Items, int Total)> GetAllAsync(string? search, ItemType? type, ItemStatus? status, int? categoryId, string? location, int page, int pageSize, string? sort);
    Task<Item?> GetByIdAsync(int id);
    Task<Item> CreateAsync(CreateItemRequest request, int? reporterId);
    Task<Item?> UpdateAsync(int id, CreateItemRequest request, int userId, bool isAdmin);
    Task<bool> DeleteAsync(int id, int userId, bool isAdmin);
}
