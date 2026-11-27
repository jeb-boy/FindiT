using FindIt.Api.Models;

namespace FindIt.Api.Services;

public interface INotificationService
{
    Task NotifyAsync(string recipientEmail, int? userId, string title, string message, string type, int? itemId = null, int? claimId = null);
    Task<List<Notification>> GetForUserAsync(int userId, bool unreadOnly = false);
    Task MarkReadAsync(int notificationId, int userId);
    Task MarkAllReadAsync(int userId);
}
