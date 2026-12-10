using AutoShine.Models.Entities;

namespace AutoShine.Repository.Interfaces;

public interface INotificationRepository : IGenericRepository<Notification>
{
    /// <summary>The user's newest notifications first.</summary>
    Task<List<Notification>> GetForUserAsync(int userId, int take);
    Task<int> CountUnreadAsync(int userId);
    Task<List<Notification>> GetUnreadAsync(int userId);
}
