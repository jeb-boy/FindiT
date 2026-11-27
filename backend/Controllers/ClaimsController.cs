
using System.Security.Claims;
using FindIt.Api.Data;
using FindIt.Api.DTOs;
using FindIt.Api.Models;
using FindIt.Api.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Api.Controllers;

[ApiController]
[Route("api/v1")]
public class ClaimsController(
    FindItDbContext db,
    INotificationService notify,
    IActivityLogService log) : ControllerBase
{
    private int? CurrentUserId
    {
        get
        {
            var id = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return int.TryParse(id, out var uid) ? uid : null;
        }
    }

    [Authorize]
    [HttpGet("items/{itemId:int}/claims")]
    public async Task<IActionResult> GetForItem(int itemId)
    {
        if (!await db.Items.AnyAsync(x => x.Id == itemId))
            return NotFound(new { message = "Item not found." });

        return Ok(await db.Claims
            .Where(x => x.ItemId == itemId)
            .OrderByDescending(x => x.CreatedAt)
            .ToListAsync());
    }

    [Authorize]
    [HttpPost("items/{itemId:int}/claims")]
    public async Task<IActionResult> Create(
        int itemId,
        [FromBody] CreateClaimRequest request)
    {
        var item = await db.Items
            .Include(i => i.Reporter)
            .FirstOrDefaultAsync(x => x.Id == itemId);

        if (item is null)
            return NotFound(new { message = "Item not found." });

        if (item.Type != ItemType.Found ||
            item.Status is ItemStatus.Claimed
                or ItemStatus.Returned
                or ItemStatus.Archived)
        {
            return Conflict(new
            {
                message = "This item is not available for claiming."
            });
        }

        if (CurrentUserId.HasValue && item.ReporterId == CurrentUserId)
        {
            return Conflict(new
            {
                message = "You cannot claim your own item."
            });
        }

        // Prevent duplicate active claims by the same user.
        var email = (
            User.FindFirstValue(ClaimTypes.Email)
            ?? request.ClaimantEmail
        ).Trim().ToLowerInvariant();

        if (await db.Claims.AnyAsync(c =>
            c.ItemId == itemId &&
            c.ClaimantEmail == email &&
            c.Status == ClaimStatus.Pending))
        {
            return Conflict(new
            {
                message = "You already have a pending claim for this item."
            });
        }

        // Explicitly reference the FindIt database Claim model.
        var claim = new FindIt.Api.Models.Claim
        {
            ItemId = itemId,
            ClaimantId = CurrentUserId,
            ClaimantName =
                User.FindFirstValue(ClaimTypes.Name)
                ?? request.ClaimantName.Trim(),
            ClaimantEmail = email,
            ProofDescription = request.ProofDescription.Trim()
        };

        db.Claims.Add(claim);
        await db.SaveChangesAsync();

        // Notify the item reporter.
        await notify.NotifyAsync(
            item.ReporterEmail,
            item.ReporterId,
            "New claim received",
            $"Someone submitted a claim for your item \"{item.Title}\".",
            "claim",
            item.Id,
            claim.Id);

        await log.LogAsync(
            CurrentUserId,
            email,
            "CreateClaim",
            "Claim",
            claim.Id,
            $"Item {itemId}");

        return Created(
            $"/api/v1/items/{itemId}/claims/{claim.Id}",
            claim);
    }

    [Authorize]
    [HttpGet("claims/mine")]
    public async Task<IActionResult> MyClaims()
    {
        if (CurrentUserId is null)
            return Unauthorized();

        var email = User.FindFirstValue(ClaimTypes.Email) ?? "";

        var claims = await db.Claims
            .Include(c => c.Item)
            .ThenInclude(i => i!.Category)
            .Where(c =>
                c.ClaimantId == CurrentUserId ||
                c.ClaimantEmail == email)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        return Ok(claims);
    }
}
