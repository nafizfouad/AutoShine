using AutoShine.Common;
using AutoShine.Service.DTOs.Notifications;
using AutoShine.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoShine.Controllers;

/// <summary>The signed-in user's notifications.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly INotificationService _notifications;
    public NotificationsController(INotificationService notifications) => _notifications = notifications;

    [HttpGet]
    public async Task<ActionResult<ApiResponse<NotificationListDto>>> Get([FromQuery] int take = 30)
        => Ok(ApiResponse<NotificationListDto>.Ok(await _notifications.GetForUserAsync(User.GetUserId(), take)));

    [HttpGet("unread-count")]
    public async Task<ActionResult<ApiResponse<int>>> UnreadCount()
        => Ok(ApiResponse<int>.Ok(await _notifications.CountUnreadAsync(User.GetUserId())));

    [HttpPost("{id:int}/read")]
    public async Task<ActionResult<ApiResponse<bool>>> MarkRead(int id)
    {
        var ok = await _notifications.MarkReadAsync(id, User.GetUserId());
        if (!ok) return NotFound(ApiResponse<bool>.Fail("Notification not found."));
        return Ok(ApiResponse<bool>.Ok(true));
    }

    [HttpPost("read-all")]
    public async Task<ActionResult<ApiResponse<int>>> MarkAllRead()
        => Ok(ApiResponse<int>.Ok(await _notifications.MarkAllReadAsync(User.GetUserId())));
}
