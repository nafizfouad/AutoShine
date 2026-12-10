using AutoShine.Data;
using AutoShine.Models.Entities;
using AutoShine.Repository.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace AutoShine.Repository.Implementations;

public class NotificationRepository : GenericRepository<Notification>, INotificationRepository
{
    public NotificationRepository(AppDbContext context) : base(context) { }

    public async Task<List<Notification>> GetForUserAsync(int userId, int take)
        => await _dbSet.Where(n => n.UserId == userId)
            .OrderByDescending(n => n.CreatedAt).ThenByDescending(n => n.Id)
            .Take(take)
            .ToListAsync();

    public async Task<int> CountUnreadAsync(int userId)
        => await _dbSet.CountAsync(n => n.UserId == userId && n.ReadAt == null);

    public async Task<List<Notification>> GetUnreadAsync(int userId)
        => await _dbSet.Where(n => n.UserId == userId && n.ReadAt == null).ToListAsync();
}
