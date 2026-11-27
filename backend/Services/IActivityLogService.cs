namespace FindIt.Api.Services;

public interface IActivityLogService
{
    Task LogAsync(int? userId, string actorEmail, string action, string entityType, int? entityId, string details);
}
