using FindIt.Api.Data;
using FindIt.Api.Models;

namespace FindIt.Api.Services;

public class ActivityLogService(FindItDbContext db) : IActivityLogService
{
    public async Task LogAsync(int? userId, string actorEmail, string action, string entityType, int? entityId, string details)
    {
        db.ActivityLogs.Add(new ActivityLog
        {
            UserId = userId,
            ActorEmail = actorEmail,
            Action = action,
            EntityType = entityType,
            EntityId = entityId,
            Details = details
        });
        await db.SaveChangesAsync();
    }
}
