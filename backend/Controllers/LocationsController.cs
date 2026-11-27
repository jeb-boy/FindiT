using FindIt.Api.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Api.Controllers;

[ApiController]
[Route("api/v1/locations")]
public class LocationsController(FindItDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> GetAll() =>
        Ok(await db.CampusLocations.OrderBy(l => l.Name).ToListAsync());

    [HttpGet("items-on-map")]
    public async Task<IActionResult> ItemsOnMap()
    {
        var items = await db.Items
            .Where(i => i.Latitude != null && i.Longitude != null && i.Status != Models.ItemStatus.Archived)
            .Select(i => new
            {
                i.Id, i.Title, i.Type, i.Status, i.Location,
                i.Latitude, i.Longitude, i.ImageUrl, i.CategoryId
            })
            .ToListAsync();
        return Ok(items);
    }
}
