using System.Security.Claims;
using FindIt.Api.Data;
using FindIt.Api.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Api.Controllers;

[ApiController]
[Route("api/v1/dashboard")]
public class DashboardController(FindItDbContext db) : ControllerBase
{
    [HttpGet("summary")]
    public async Task<IActionResult> Summary()
    {
        var items = db.Items.AsNoTracking();
        return Ok(new
        {
            totalItems = await items.CountAsync(),
            lostItems = await items.CountAsync(x => x.Type == ItemType.Lost),
            foundItems = await items.CountAsync(x => x.Type == ItemType.Found),
            pendingClaims = await db.Claims.CountAsync(x => x.Status == ClaimStatus.Pending),
            returnedItems = await items.CountAsync(x => x.Status == ItemStatus.Returned),
            approvedClaims = await db.Claims.CountAsync(x => x.Status == ClaimStatus.Approved)
        });
    }

    [Authorize]
    [HttpGet("mine")]
    public async Task<IActionResult> MyStats()
    {
        var userId = int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "";
        var myItems = db.Items.Where(i => i.ReporterId == userId || i.ReporterEmail == email);
        var myClaims = db.Claims.Where(c => c.ClaimantId == userId || c.ClaimantEmail == email);
        return Ok(new
        {
            totalReports = await myItems.CountAsync(),
            lostItems = await myItems.CountAsync(x => x.Type == ItemType.Lost),
            foundItems = await myItems.CountAsync(x => x.Type == ItemType.Found),
            pendingClaims = await myClaims.CountAsync(x => x.Status == ClaimStatus.Pending),
            approvedClaims = await myClaims.CountAsync(x => x.Status == ClaimStatus.Approved),
            returnedItems = await myItems.CountAsync(x => x.Status == ItemStatus.Returned)
        });
    }
}
