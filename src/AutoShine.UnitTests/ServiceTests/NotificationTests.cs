using AutoShine.Models.Entities;
using AutoShine.Models.Enums;
using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.DTOs.Schedules;
using AutoShine.Service.Implementations;
using AutoShine.UnitTests.Helpers;
using Xunit;

namespace AutoShine.UnitTests.ServiceTests;

/// <summary>Employees can't cancel, leave conflicts are previewed, and the right people are notified.</summary>
public class NotificationTests
{
    private static readonly DateOnly DayAfterTomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));
    private static DateTime At(int hour) =>
        DateTime.SpecifyKind(DayAfterTomorrow.ToDateTime(new TimeOnly(hour, 0)), DateTimeKind.Utc);
    private static DateTime Day => DayAfterTomorrow.ToDateTime(TimeOnly.MinValue);

    /// <summary>Employees 1 (Alice) and 2 (Bob) work every day 09–17 UTC; customer 100; admin 200; package 1.</summary>
    private static async Task<ServiceFixture> BuildAsync()
    {
        var fx = new ServiceFixture();
        fx.Ctx.Users.AddRange(Seed.Employee(1), Seed.Employee(2, "Bob", "Brown"), Seed.Customer(100), Seed.Admin(200));
        fx.Ctx.EmployeeScheduleTemplates.AddRange(
            Seed.Template(1, 1, workingDays: 0b1111111), Seed.Template(2, 2, workingDays: 0b1111111));
        fx.Ctx.Packages.Add(Seed.Package(1, durationMin: 60));
        await fx.Ctx.SaveChangesAsync();
        return fx;
    }

    private static List<Notification> For(ServiceFixture fx, int userId) =>
        fx.Ctx.Notifications.Where(n => n.UserId == userId).OrderBy(n => n.Id).ToList();

    [Fact]
    public async Task Employee_CannotCancelAssignedBooking()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);
        var booking = await svc.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 1, null));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.CancelBookingAsync(booking.Id, 1, UserRole.Employee));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.UpdateBookingStatusAsync(booking.Id, BookingStatus.Cancelled, 1, UserRole.Employee));
    }

    [Fact]
    public async Task NewBooking_NotifiesTheAssignedEmployee()
    {
        using var fx = await BuildAsync();
        await new BookingService(fx.Uow, fx.Mapper).CreateBookingAsync(100, new CreateBookingDto(1, At(10), 2, null));

        var n = Assert.Single(For(fx, 2));
        Assert.Equal("New job booked", n.Title);
        Assert.Contains("Bob Jones booked a Package 1", n.Message);
        Assert.Empty(For(fx, 1));
    }

    [Fact]
    public async Task LeaveConflicts_ListTheEmployeesBookingsInThePeriod()
    {
        using var fx = await BuildAsync();
        var bookings = new BookingService(fx.Uow, fx.Mapper);
        await bookings.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 1, null));
        await bookings.CreateBookingAsync(100, new CreateBookingDto(1, At(12), 2, null));
        var svc = new ScheduleService(fx.Uow, fx.Mapper);

        var conflicts = (await svc.GetLeaveConflictsAsync(1, Day, null)).ToList();

        Assert.Equal(At(10), Assert.Single(conflicts).StartTime);
        Assert.Empty(await svc.GetLeaveConflictsAsync(1, Day.AddDays(1), Day.AddDays(3)));
    }

    [Fact]
    public async Task ApprovedLeave_TellsCustomerWhoChoseTheEmployee_AndTheNewEmployee()
    {
        using var fx = await BuildAsync();
        var bookings = new BookingService(fx.Uow, fx.Mapper);
        var chosen = await bookings.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 1, null));
        var schedule = new ScheduleService(fx.Uow, fx.Mapper);

        var request = await schedule.RequestLeaveAsync(1, new LeaveRequestDto(Day, null, "Wedding"));
        Assert.Contains(For(fx, 200), n => n.Title == "New leave request" && n.Message.Contains("1 booking"));

        await schedule.ApproveLeaveAsync(request.Id, new ReviewLeaveDto("Congratulations"));

        Assert.Equal(2, (await fx.Uow.Bookings.GetByIdAsync(chosen.Id))!.EmployeeId);
        var customer = Assert.Single(For(fx, 100));
        Assert.Equal("Your booking has changed", customer.Title);
        Assert.Contains("Alice Smith is no longer available", customer.Message);
        Assert.Contains("Bob Brown will look after you", customer.Message);
        Assert.Contains(For(fx, 2), n => n.Title == "New job assigned");
        Assert.Contains(For(fx, 1), n => n.Title == "Leave approved" && n.Message.Contains("Congratulations"));
    }

    [Fact]
    public async Task ApprovedLeave_DoesNotNotifyCustomerWithoutAPreference()
    {
        using var fx = await BuildAsync();
        var bookings = new BookingService(fx.Uow, fx.Mapper);
        var anyone = await bookings.CreateBookingAsync(100, new CreateBookingDto(1, At(10), null, null));
        var schedule = new ScheduleService(fx.Uow, fx.Mapper);
        var request = await schedule.RequestLeaveAsync(anyone.EmployeeId!.Value, new LeaveRequestDto(Day, null, null));

        await schedule.ApproveLeaveAsync(request.Id, new ReviewLeaveDto(null));

        Assert.Empty(For(fx, 100));
    }

    [Fact]
    public async Task UnmovableBookings_AlertAdmins()
    {
        using var fx = await BuildAsync();
        var bookings = new BookingService(fx.Uow, fx.Mapper);
        await bookings.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 1, null));
        await bookings.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 2, null)); // Bob is busy too

        await new ScheduleService(fx.Uow, fx.Mapper).CreateLeaveAsync(new CreateLeaveDto(1, Day, null, null));

        Assert.Contains(For(fx, 200), n => n.Title == "Bookings need a new employee" && n.Link == "/bookings?filter=attention");
        Assert.Contains(For(fx, 1), n => n.Title == "Leave added to your schedule");
    }

    [Fact]
    public async Task StatusChanges_KeepTheCustomerInformed()
    {
        using var fx = await BuildAsync();
        // Manual confirmation, so the customer hears when the shop confirms.
        var svc = new BookingService(fx.Uow, fx.Mapper, new AutoShine.Service.Common.ShopSettings { AutoConfirmBookings = false });
        var booking = await svc.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 1, null));

        await svc.UpdateBookingStatusAsync(booking.Id, BookingStatus.Confirmed, 1, UserRole.Employee);
        await svc.CancelBookingAsync(booking.Id, 200, UserRole.Admin);

        Assert.Equal(new[] { "Booking confirmed", "Booking cancelled" }, For(fx, 100).Select(n => n.Title));
        Assert.Contains(For(fx, 1), n => n.Title == "Job cancelled");
    }

    [Fact]
    public async Task CustomerCancel_NotifiesTheEmployeeOnly()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);
        var booking = await svc.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 1, null));

        await svc.CancelBookingAsync(booking.Id, 100, UserRole.Customer);

        Assert.Contains(For(fx, 1), n => n.Title == "Booking cancelled" && n.Message.StartsWith("Bob Jones cancelled"));
        Assert.Empty(For(fx, 100));
    }

    [Fact]
    public async Task CompletingAJob_InvitesAReviewAndWarnsAdminsAboutLowStock()
    {
        using var fx = await BuildAsync();
        fx.Ctx.InventoryItems.Add(Seed.InventoryItem(1, stock: 7)); // minimum 5
        fx.Ctx.PackageItems.Add(new PackageItem { PackageId = 1, InventoryItemId = 1, QuantityRequired = 3 });
        await fx.Ctx.SaveChangesAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);
        var booking = await svc.CreateBookingAsync(100, new CreateBookingDto(1, At(10), 1, null));
        var b = (await fx.Uow.Bookings.GetByIdAsync(booking.Id))!;
        b.StartTime = DateTime.UtcNow.AddMinutes(-1);
        b.EndTime = b.StartTime.AddHours(1);
        await fx.Ctx.SaveChangesAsync();

        foreach (var status in new[] { BookingStatus.InProgress, BookingStatus.Completed })
            await svc.UpdateBookingStatusAsync(booking.Id, status, 1, UserRole.Employee);

        Assert.Contains(For(fx, 100), n => n.Title == "Service completed");
        var stock = Assert.Single(For(fx, 200));
        Assert.Equal("Item 1 is running low", stock.Title);
        Assert.StartsWith("4 pieces left", stock.Message);
    }

    [Fact]
    public async Task Reading_MarksOneOrAllAndOnlyTheOwnersNotifications()
    {
        using var fx = await BuildAsync();
        var svc = new NotificationService(fx.Uow);
        await svc.NotifyAsync(1, "A", "First");
        await svc.NotifyAsync(1, "B", "Second");
        await svc.NotifyAsync(2, "C", "For someone else");

        var list = await svc.GetForUserAsync(1);
        Assert.Equal(2, list.UnreadCount);
        Assert.Equal("B", list.Items.First().Title); // newest first

        var first = list.Items.Last();
        Assert.False(await svc.MarkReadAsync(first.Id, 2));
        Assert.True(await svc.MarkReadAsync(first.Id, 1));
        Assert.Equal(1, await svc.CountUnreadAsync(1));

        Assert.Equal(1, await svc.MarkAllReadAsync(1));
        Assert.Equal(0, await svc.CountUnreadAsync(1));
        Assert.Equal(1, await svc.CountUnreadAsync(2));
    }
}
