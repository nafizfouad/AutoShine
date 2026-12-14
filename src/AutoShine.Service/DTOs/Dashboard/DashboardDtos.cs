using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.DTOs.Inventory;

namespace AutoShine.Service.DTOs.Dashboard;

/// <summary>
/// "Today" and "this month" are calendar periods in the shop's time zone.
/// TodayBookings are appointments scheduled for today; NewBookingsToday were made today.
/// Completed jobs and revenue count by the day the job was completed.
/// </summary>
public record AdminDashboardDto(
    int TotalUsers,
    int TotalBookings,
    int TodayBookings,
    int PendingBookings,
    int ActivePackages,
    int CompletedThisMonth,
    decimal RevenueThisMonth,
    IEnumerable<BookingDto> RecentBookings,
    IEnumerable<InventoryItemDto> LowStockItems,
    int PendingLeaveRequests = 0,
    int BookingsNeedingAttention = 0,
    int NewBookingsToday = 0
);
