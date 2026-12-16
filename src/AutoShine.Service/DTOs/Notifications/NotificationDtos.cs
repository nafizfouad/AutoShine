namespace AutoShine.Service.DTOs.Notifications;

public record NotificationDto(int Id, string Title, string Message, string? Link, bool IsRead, DateTime CreatedAt);

public record NotificationListDto(IEnumerable<NotificationDto> Items, int UnreadCount);
