using System.Security.Claims;
using FindIt.Api.DTOs;
using FindIt.Api.Models;
using FindIt.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FindIt.Api.Controllers;

[ApiController]
[Route("api/v1/items")]
public class ItemsController(IItemService service, IImageService imageService, IActivityLogService logService) : ControllerBase
{
    private int? CurrentUserId
    {
        get
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(id, out var uid) ? uid : null;
        }
    }
    private bool IsAdmin => User.IsInRole("Admin");

    [HttpGet]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] ItemType? type,
        [FromQuery] ItemStatus? status,
        [FromQuery] int? categoryId,
        [FromQuery] string? location,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 12,
        [FromQuery] string? sort = "newest")
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 50);
        var (items, total) = await service.GetAllAsync(search, type, status, categoryId, location, page, pageSize, sort);
        return Ok(new { items, total, page, pageSize, totalPages = (int)Math.Ceiling(total / (double)pageSize) });
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> GetById(int id)
    {
        var item = await service.GetByIdAsync(id);
        return item is null ? NotFound(new { message = "Item not found." }) : Ok(item);
    }

    [Authorize]
    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateItemRequest request)
    {
        try
        {
            if (CurrentUserId is null) return Unauthorized();
            // Prefer authenticated user identity
            request.ReporterName = User.FindFirstValue(ClaimTypes.Name) ?? request.ReporterName;
            request.ReporterEmail = User.FindFirstValue(ClaimTypes.Email) ?? request.ReporterEmail;
            var item = await service.CreateAsync(request, CurrentUserId);
            await logService.LogAsync(CurrentUserId, request.ReporterEmail, "CreateItem", "Item", item.Id, item.Title);
            return CreatedAtAction(nameof(GetById), new { id = item.Id }, item);
        }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [Authorize]
    [HttpPut("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] CreateItemRequest request)
    {
        try
        {
            if (CurrentUserId is null) return Unauthorized();
            var item = await service.UpdateAsync(id, request, CurrentUserId.Value, IsAdmin);
            if (item is null) return NotFound(new { message = "Item not found." });
            await logService.LogAsync(CurrentUserId, User.FindFirstValue(ClaimTypes.Email) ?? "", "UpdateItem", "Item", id, item.Title);
            return Ok(item);
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
        catch (ArgumentException ex) { return BadRequest(new { message = ex.Message }); }
    }

    [Authorize]
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        try
        {
            if (CurrentUserId is null) return Unauthorized();
            var ok = await service.DeleteAsync(id, CurrentUserId.Value, IsAdmin);
            if (!ok) return NotFound(new { message = "Item not found." });
            await logService.LogAsync(CurrentUserId, User.FindFirstValue(ClaimTypes.Email) ?? "", "DeleteItem", "Item", id, "");
            return NoContent();
        }
        catch (UnauthorizedAccessException) { return Forbid(); }
    }

    [Authorize]
    [HttpPost("upload")]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadImage(IFormFile file)
    {
        var (success, url, error) = await imageService.SaveAsync(file);
        if (!success) return BadRequest(new { message = error });
        return Ok(new { imageUrl = url });
    }
}
