using System.Security.Claims;
using FindIt.Api.Data;
using FindIt.Api.Models;
using FindIt.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;

namespace FindIt.Api.Controllers;

[Authorize]
[ApiController]
[Route("api/v1/qr")]
public class QrController(FindItDbContext db, IActivityLogService log, INotificationService notify) : ControllerBase
{
    [HttpGet("{itemId:int}")]
    public async Task<IActionResult> GetQr(int itemId)
    {
        var item = await db.Items.FindAsync(itemId);
        if (item is null || string.IsNullOrEmpty(item.QrCode))
            return NotFound(new { message = "No QR code available for this item." });

        // Only admin or claimant of approved claim
        var isAdmin = User.IsInRole("Admin");
        var email = User.FindFirstValue(ClaimTypes.Email) ?? "";
        var hasApproved = await db.Claims.AnyAsync(c => c.ItemId == itemId && c.Status == ClaimStatus.Approved &&
            (c.ClaimantEmail == email || c.ClaimantId == int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!)));
        if (!isAdmin && !hasApproved) return Forbid();

        using var gen = new QRCodeGenerator();
        var data = gen.CreateQrCode($"FINDIT-HANDOVER:{item.QrCode}", QRCodeGenerator.ECCLevel.Q);
        var png = new PngByteQRCode(data);
        var bytes = png.GetGraphic(8);
        return File(bytes, "image/png");
    }

    [Authorize(Roles = "Admin")]
    [HttpPost("verify")]
    public async Task<IActionResult> Verify([FromBody] VerifyQrRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Code))
            return BadRequest(new { message = "QR code is required." });

        var item = await db.Items.FirstOrDefaultAsync(i => i.QrCode == request.Code.Trim());
        if (item is null) return NotFound(new { message = "Invalid QR code." });
        if (item.QrUsed) return Conflict(new { message = "This QR code has already been used." });

        item.QrUsed = true;
        item.Status = ItemStatus.Returned;
        item.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        var adminEmail = User.FindFirstValue(ClaimTypes.Email) ?? "admin";
        await log.LogAsync(int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid) ? uid : null,
            adminEmail, "QrHandover", "Item", item.Id, "Item returned via QR");

        await notify.NotifyAsync(item.ReporterEmail, item.ReporterId,
            "Item returned", $"Your item \"{item.Title}\" has been confirmed returned.", "return", item.Id);

        return Ok(new { message = "Handover confirmed. Item marked as returned.", itemId = item.Id, title = item.Title });
    }
}

public class VerifyQrRequest
{
    public string Code { get; set; } = "";
}
