using AutoShine.Models.Entities;
using AutoShine.Models.Enums;
using AutoShine.Repository.Interfaces;
using AutoShine.Service.DTOs.Notifications;
using AutoShine.Service.Interfaces;

namespace AutoShine.Service.Implementations;

public class NotificationService : INotificationService
{
    private const int MaxTake = 100;
    private readonly IUnitOfWork _uow;

    public NotificationService(IUnitOfWork uow) => _uow = uow;

    public async Task NotifyAsync(int userId, string title, string message, string? link = null)
    {
        await _uow.Notifications.AddAsync(Create(userId, title, message, link));
        await _uow.SaveChangesAsync();
    }

    public async Task NotifyAdminsAsync(string title, string message, string? link = null)
    {
        var admins = (await _uow.Users.GetByRoleAsync(UserRole.Admin)).Where(a => a.IsActive).ToList();
        if (admins.Count == 0) return;
        foreach (var admin in admins)
            await _uow.Notifications.AddAsync(Create(admin.Id, title, message, link));
        await _uow.SaveChangesAsync();
    }

    public async Task<NotificationListDto> GetForUserAsync(int userId, int take = 30)
    {
        take = Math.Clamp(take, 1, MaxTake);
        var items = await _uow.Notifications.GetForUserAsync(userId, take);
        return new NotificationListDto(items.Select(ToDto).ToList(), await _uow.Notifications.CountUnreadAsync(userId));
    }

    public Task<int> CountUnreadAsync(int userId) => _uow.Notifications.CountUnreadAsync(userId);

    public async Task<bool> MarkReadAsync(int id, int userId)
    {
        var notification = await _uow.Notifications.GetByIdAsync(id);
        if (notification == null || notification.UserId != userId) return false;
        if (notification.ReadAt == null)
        {
            notification.ReadAt = DateTime.UtcNow;
            await _uow.SaveChangesAsync();
        }
        return true;
    }

    public async Task<int> MarkAllReadAsync(int userId)
    {
        var unread = await _uow.Notifications.GetUnreadAsync(userId);
        var now = DateTime.UtcNow;
        foreach (var n in unread) n.ReadAt = now;
        if (unread.Count > 0) await _uow.SaveChangesAsync();
        return unread.Count;
    }

    private static Notification Create(int userId, string title, string message, string? link) => new()
    {
        UserId = userId,
        Title = Clip(title, 120),
        Message = Clip(message, 500),
        Link = link
    };

    private static string Clip(string text, int max) => text.Length <= max ? text : text[..(max - 1)] + "…";

    private static NotificationDto ToDto(Notification n) =>
        new(n.Id, n.Title, n.Message, n.Link, n.ReadAt != null, n.CreatedAt);
}
