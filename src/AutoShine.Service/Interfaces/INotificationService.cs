using AutoShine.Service.DTOs.Notifications;

namespace AutoShine.Service.Interfaces;

public interface INotificationService
{
    Task NotifyAsync(int userId, string title, string message, string? link = null);
    /// <summary>Sends the same notification to every active admin.</summary>
    Task NotifyAdminsAsync(string title, string message, string? link = null);

    Task<NotificationListDto> GetForUserAsync(int userId, int take = 30);
    Task<int> CountUnreadAsync(int userId);
    Task<bool> MarkReadAsync(int id, int userId);
    Task<int> MarkAllReadAsync(int userId);
}
