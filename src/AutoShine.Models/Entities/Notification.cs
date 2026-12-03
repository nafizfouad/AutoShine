using AutoShine.Models.Common;

namespace AutoShine.Models.Entities;

/// <summary>A message for one user, shown under the bell in the top bar.</summary>
public class Notification : BaseEntity
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;

    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    /// <summary>App path the notification opens, e.g. "/bookings".</summary>
    public string? Link { get; set; }
    public DateTime? ReadAt { get; set; }
}
