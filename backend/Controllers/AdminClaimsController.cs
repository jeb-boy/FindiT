using System.Security.Claims;
using FindIt.Api.Data;
using FindIt.Api.Models;
using FindIt.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Api.Controllers;

[Authorize(Roles = "Admin")]
[ApiController]
[Route("api/v1/admin")]
public class AdminClaimsController(FindItDbContext db, INotificationService notify, IActivityLogService log) : ControllerBase
{
    [HttpGet("claims")]
    public async Task<IActionResult> GetAll([FromQuery] ClaimStatus? status)
    {
        var q = db.Claims.Include(x => x.Item).ThenInclude(i => i!.Category).AsQueryable();
        if (status.HasValue) q = q.Where(c => c.Status == status.Value);
        return Ok(await q.OrderByDescending(x => x.CreatedAt).ToListAsync());
    }

    [HttpPatch("claims/{id:int}/status")]
    public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateClaimStatusRequest request)
    {
        var claim = await db.Claims.Include(x => x.Item).FirstOrDefaultAsync(x => x.Id == id);
        if (claim is null) return NotFound(new { message = "Claim not found." });
        if (!Enum.TryParse<ClaimStatus>(request.Status, true, out var status))
            return BadRequest(new { message = "Invalid claim status." });

        claim.Status = status;
        claim.ResolvedAt = DateTime.UtcNow;
        claim.AdminNotes = request.Notes;

        if (status == ClaimStatus.Approved && claim.Item is not null)
        {
            claim.Item.Status = ItemStatus.Claimed;
            // Generate QR for handover
            claim.Item.QrCode = Guid.NewGuid().ToString("N")[..16];
            claim.Item.QrGeneratedAt = DateTime.UtcNow;
            claim.Item.QrUsed = false;
        }

        await db.SaveChangesAsync();

        var msg = status == ClaimStatus.Approved
            ? $"Your claim for \"{claim.Item?.Title}\" was approved. Present the QR code at handover."
            : $"Your claim for \"{claim.Item?.Title}\" was rejected.";
        await notify.NotifyAsync(claim.ClaimantEmail, claim.ClaimantId,
            status == ClaimStatus.Approved ? "Claim approved" : "Claim rejected",
            msg, status == ClaimStatus.Approved ? "approval" : "rejection", claim.ItemId, claim.Id);

        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        await log.LogAsync(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null,
            adminEmail, $"Claim{status}", "Claim", id, request.Notes ?? "");

        return Ok(claim);
    }

    [HttpGet("users")]
    public async Task<IActionResult> GetUsers([FromQuery] string? search)
    {
        var q = db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var t = search.Trim().ToLower();
            q = q.Where(u => u.Email.Contains(t) || u.FullName.ToLower().Contains(t));
        }
        return Ok(await q.OrderBy(u => u.FullName).Select(u => new
        {
            u.Id, u.FullName, u.Email, u.Role, u.IsActive, u.CreatedAt, u.LastLoginAt
        }).ToListAsync());
    }

    [HttpPatch("users/{id:int}/status")]
    public async Task<IActionResult> SetUserActive(int id, [FromBody] SetActiveRequest request)
    {
        var user = await db.Users.FindAsync(id);
        if (user is null) return NotFound();
        if (user.Role == "Admin") return BadRequest(new { message = "Cannot modify administrator accounts this way." });
        user.IsActive = request.IsActive;
        await db.SaveChangesAsync();
        return Ok(new { user.Id, user.IsActive });
    }

    [HttpGet("activity")]
    public async Task<IActionResult> Activity([FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] int page = 1)
    {
        var q = db.ActivityLogs.AsNoTracking().AsQueryable();
        if (from.HasValue) q = q.Where(a => a.CreatedAt >= from.Value);
        if (to.HasValue) q = q.Where(a => a.CreatedAt <= to.Value);
        var total = await q.CountAsync();
        var items = await q.OrderByDescending(a => a.CreatedAt).Skip((page - 1) * 50).Take(50).ToListAsync();
        return Ok(new { items, total, page });
    }

    [HttpGet("analytics")]
    public async Task<IActionResult> Analytics()
    {
        var items = db.Items.AsNoTracking();
        var claims = db.Claims.AsNoTracking();
        var byCategory = await items.GroupBy(i => i.Category!.Name)
            .Select(g => new { category = g.Key, count = g.Count() }).ToListAsync();
        var monthly = await items
            .GroupBy(i => new { i.CreatedAt.Year, i.CreatedAt.Month })
            .Select(g => new { year = g.Key.Year, month = g.Key.Month, count = g.Count() })
            .OrderBy(x => x.year).ThenBy(x => x.month)
            .ToListAsync();

        return Ok(new
        {
            totalItems = await items.CountAsync(),
            lostItems = await items.CountAsync(x => x.Type == ItemType.Lost),
            foundItems = await items.CountAsync(x => x.Type == ItemType.Found),
            pendingClaims = await claims.CountAsync(x => x.Status == ClaimStatus.Pending),
            approvedClaims = await claims.CountAsync(x => x.Status == ClaimStatus.Approved),
            rejectedClaims = await claims.CountAsync(x => x.Status == ClaimStatus.Rejected),
            returnedItems = await items.CountAsync(x => x.Status == ItemStatus.Returned),
            registeredUsers = await db.Users.CountAsync(),
            byCategory,
            monthly,
            claimApprovalRate = await claims.CountAsync() == 0 ? 0 :
                (double)await claims.CountAsync(x => x.Status == ClaimStatus.Approved) / await claims.CountAsync()
        });
    }

    [HttpGet("export/csv")]
    public async Task<IActionResult> ExportCsv()
    {
        var items = await db.Items.Include(i => i.Category).OrderByDescending(i => i.CreatedAt).ToListAsync();
        var sb = new System.Text.StringBuilder();
        sb.AppendLine("Id,Title,Type,Status,Location,Category,Reporter,Email,DateOccurred,CreatedAt");
        foreach (var i in items)
        {
            sb.AppendLine($"{i.Id},\"{i.Title.Replace("\"", "\"\"")}\",{i.Type},{i.Status},\"{i.Location}\",\"{i.Category?.Name}\",\"{i.ReporterName}\",{i.ReporterEmail},{i.DateOccurred:yyyy-MM-dd},{i.CreatedAt:o}");
        }
        return File(System.Text.Encoding.UTF8.GetBytes(sb.ToString()), "text/csv", $"findit-items-{DateTime.UtcNow:yyyyMMdd}.csv");
    }
}

public class UpdateClaimStatusRequest
{
    public string Status { get; set; } = "";
    public string? Notes { get; set; }
}

public class SetActiveRequest
{
    public bool IsActive { get; set; }
}
