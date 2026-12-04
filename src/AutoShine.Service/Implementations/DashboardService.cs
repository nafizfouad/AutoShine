using AutoShine.Models.Enums;
using AutoShine.Repository.Interfaces;
using AutoShine.Service.Common;
using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.DTOs.Dashboard;
using AutoShine.Service.DTOs.Inventory;
using AutoShine.Service.Interfaces;
using MapsterMapper;

namespace AutoShine.Service.Implementations;

public class DashboardService : IDashboardService
{
    private readonly IUnitOfWork _uow;
    private readonly IMapper _mapper;
    private readonly ShopSettings _shop;
    private readonly IBookingService _bookings;

    public DashboardService(IUnitOfWork uow, IMapper mapper, ShopSettings? shop = null, IBookingService? bookings = null)
    {
        _uow = uow;
        _mapper = mapper;
        _shop = shop ?? new ShopSettings();
        _bookings = bookings ?? new BookingService(uow, mapper, _shop);
    }

    public async Task<AdminDashboardDto> GetAdminSummaryAsync()
    {
        var today = _shop.ToShopDate(DateTime.UtcNow);
        var (dayStart, dayEnd) = (StartOf(today), StartOf(today.AddDays(1)));
        var monthFirst = new DateOnly(today.Year, today.Month, 1);
        var (monthStart, monthEnd) = (StartOf(monthFirst), StartOf(monthFirst.AddMonths(1)));

        var completedThisMonth = (await _uow.Bookings.FindAsync(b =>
            b.Status == BookingStatus.Completed && b.CompletedAt >= monthStart && b.CompletedAt < monthEnd)).ToList();

        var (recent, _) = await _uow.Bookings.GetPagedAsync(1, 5,
            orderBy: q => q.OrderByDescending(b => b.CreatedAt),
            includeProperties: "Customer,Employee,Package,Review,Items.InventoryItem");

        return new AdminDashboardDto(
            TotalUsers: await _uow.Users.CountAsync(),
            TotalBookings: await _uow.Bookings.CountAsync(),
            TodayBookings: await _uow.Bookings.CountAsync(b =>
                b.StartTime >= dayStart && b.StartTime < dayEnd && b.Status != BookingStatus.Cancelled),
            PendingBookings: await _uow.Bookings.CountAsync(b => b.Status == BookingStatus.Pending),
            ActivePackages: await _uow.Packages.CountAsync(p => p.IsActive),
            CompletedThisMonth: completedThisMonth.Count,
            RevenueThisMonth: completedThisMonth.Sum(b => b.Price),
            RecentBookings: _mapper.Map<IEnumerable<BookingDto>>(recent).ToList(),
            LowStockItems: _mapper.Map<IEnumerable<InventoryItemDto>>(await _uow.Inventory.GetLowStockItemsAsync()),
            PendingLeaveRequests: await _uow.Schedules.CountLeavesAsync(LeaveStatus.Pending),
            BookingsNeedingAttention: (await _bookings.GetBookingsNeedingAttentionAsync()).Count(),
            NewBookingsToday: await _uow.Bookings.CountAsync(b => b.CreatedAt >= dayStart && b.CreatedAt < dayEnd));
    }

    private DateTime StartOf(DateOnly date) =>
        _shop.ToUtc(date, TimeSpan.Zero) ?? DateTimeUtil.AsUtcDate(date);
}
