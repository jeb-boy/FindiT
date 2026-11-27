using FindIt.Api.Data;
using FindIt.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace FindIt.Api.Services;

public class NotificationService(FindItDbContext db) : INotificationService
{
    public async Task NotifyAsync(string recipientEmail, int? userId, string title, string message, string type, int? itemId = null, int? claimId = null)
    {
        db.Notifications.Add(new Notification
        {
            RecipientEmail = recipientEmail.ToLowerInvariant(),
            UserId = userId,
            Title = title,
            Message = message,
            Type = type,
            RelatedItemId = itemId,
            RelatedClaimId = claimId
        });
        await db.SaveChangesAsync();
    }

    public async Task<List<Notification>> GetForUserAsync(int userId, bool unreadOnly = false)
    {
        var q = db.Notifications.Where(n => n.UserId == userId);
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        return await q.OrderByDescending(n => n.CreatedAt).Take(50).ToListAsync();
    }

    public async Task MarkReadAsync(int notificationId, int userId)
    {
        var n = await db.Notifications.FirstOrDefaultAsync(x => x.Id == notificationId && x.UserId == userId);
        if (n is null) return;
        n.IsRead = true;
        await db.SaveChangesAsync();
    }

    public async Task MarkAllReadAsync(int userId)
    {
        await db.Notifications.Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));
    }
}
