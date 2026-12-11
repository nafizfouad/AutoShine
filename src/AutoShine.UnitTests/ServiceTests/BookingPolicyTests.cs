using AutoShine.Models.Entities;
using AutoShine.Models.Enums;
using AutoShine.Service.Common;
using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.Implementations;
using AutoShine.UnitTests.Helpers;
using Xunit;

namespace AutoShine.UnitTests.ServiceTests;

/// <summary>Who may start and complete jobs and when, the customer change window, rescheduling, and revenue timing.</summary>
public class BookingPolicyTests
{
    private static readonly DateOnly DayAfterTomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(2));

    private static DateTime At(DateOnly day, int hour, int minute = 0) =>
        DateTime.SpecifyKind(day.ToDateTime(new TimeOnly(hour, minute)), DateTimeKind.Utc);

    /// <summary>Employees 1 (Alice, $30/h) and 2 (Bob, default $25/h) work every day 09–17 UTC; customers 100 and 101; package 1.</summary>
    private static async Task<ServiceFixture> BuildAsync()
    {
        var fx = new ServiceFixture();
        var alice = Seed.Employee(1);
        alice.HourlyRate = 30m;
        fx.Ctx.Users.AddRange(alice, Seed.Employee(2, "Bob", "Brown"), Seed.Customer(100), Seed.Customer(101, "Cy", "Lee"));
        fx.Ctx.EmployeeScheduleTemplates.AddRange(
            Seed.Template(1, 1, workingDays: 0b1111111), Seed.Template(2, 2, workingDays: 0b1111111));
        fx.Ctx.Packages.Add(Seed.Package(1, durationMin: 60));
        await fx.Ctx.SaveChangesAsync();
        return fx;
    }

    /// <summary>A booking made two days ago (so the grace period after booking is over).</summary>
    private static async Task<Booking> AddAsync(ServiceFixture fx, int id, DateTime start,
        BookingStatus status = BookingStatus.Confirmed, int employeeId = 1, int customerId = 100)
    {
        var booking = Seed.Booking(id, customerId, employeeId, 1, status, start);
        booking.CreatedAt = DateTime.UtcNow.AddDays(-2);
        booking.Price = 49.99m;
        fx.Ctx.Bookings.Add(booking);
        await fx.Ctx.SaveChangesAsync();
        return booking;
    }

    // ── Starting and completing jobs ─────────────────────────────────────────

    [Fact]
    public async Task Admin_CannotStartOrCompleteJobs()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, DateTime.UtcNow.AddMinutes(-5));
        await AddAsync(fx, 2, DateTime.UtcNow.AddMinutes(-90), BookingStatus.InProgress, employeeId: 2);
        var svc = new BookingService(fx.Uow, fx.Mapper);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.UpdateBookingStatusAsync(1, BookingStatus.InProgress, 999, UserRole.Admin));
        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.UpdateBookingStatusAsync(2, BookingStatus.Completed, 999, UserRole.Admin));
    }

    [Fact]
    public async Task Admin_CanStillConfirmAndCancel()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, DateTime.UtcNow.AddHours(5), BookingStatus.Pending);
        await AddAsync(fx, 2, DateTime.UtcNow.AddHours(2));
        var svc = new BookingService(fx.Uow, fx.Mapper);

        Assert.Equal("Confirmed", (await svc.UpdateBookingStatusAsync(1, BookingStatus.Confirmed, 999, UserRole.Admin))!.Status);
        Assert.True(await svc.CancelBookingAsync(2, 999, UserRole.Admin)); // inside the customer window, still allowed for staff
    }

    [Fact]
    public async Task Employee_CannotStartBeforeTheBookedTime()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, DateTime.UtcNow.AddMinutes(30));
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.UpdateBookingStatusAsync(1, BookingStatus.InProgress, 1, UserRole.Employee));
        Assert.Contains("before its booked time", ex.Message);
    }

    [Fact]
    public async Task Employee_StartsAtTheBookedTimeAndCompletingRecordsWhen()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, DateTime.UtcNow.AddMinutes(-2));
        var svc = new BookingService(fx.Uow, fx.Mapper);

        Assert.Equal("InProgress", (await svc.UpdateBookingStatusAsync(1, BookingStatus.InProgress, 1, UserRole.Employee))!.Status);
        var done = await svc.UpdateBookingStatusAsync(1, BookingStatus.Completed, 1, UserRole.Employee);

        Assert.Equal("Completed", done!.Status);
        Assert.NotNull(done.CompletedAt);
        Assert.True(DateTime.UtcNow - done.CompletedAt!.Value < TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Confirm_AfterTheAppointmentEnded_Throws()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, DateTime.UtcNow.AddHours(-3), BookingStatus.Pending);
        var svc = new BookingService(fx.Uow, fx.Mapper);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.UpdateBookingStatusAsync(1, BookingStatus.Confirmed, 999, UserRole.Admin));
    }

    // ── Customer change window ───────────────────────────────────────────────

    [Fact]
    public async Task CustomerCancel_InsideCutoff_ThrowsButOutsideItWorks()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, DateTime.UtcNow.AddHours(10));
        await AddAsync(fx, 2, DateTime.UtcNow.AddHours(30));
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => svc.CancelBookingAsync(1, 100, UserRole.Customer));
        Assert.Contains("24 hours", ex.Message);
        Assert.True(await svc.CancelBookingAsync(2, 100, UserRole.Customer));
    }

    [Fact]
    public async Task CustomerCancel_JustBooked_IsAllowedDuringGracePeriod()
    {
        using var fx = await BuildAsync();
        var booking = await AddAsync(fx, 1, DateTime.UtcNow.AddHours(3));
        booking.CreatedAt = DateTime.UtcNow.AddMinutes(-5);
        await fx.Ctx.SaveChangesAsync();

        Assert.True(await new BookingService(fx.Uow, fx.Mapper).CancelBookingAsync(1, 100, UserRole.Customer));
    }

    [Fact]
    public async Task CutoffIsConfigurable()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, DateTime.UtcNow.AddHours(10));
        var shop = new ShopSettings { CustomerChangeCutoff = TimeSpan.FromHours(2) };

        Assert.True(await new BookingService(fx.Uow, fx.Mapper, shop).CancelBookingAsync(1, 100, UserRole.Customer));
    }

    [Fact]
    public async Task BookingDto_ShowsChangeDeadlineForOpenBookingsOnly()
    {
        using var fx = await BuildAsync();
        var open = await AddAsync(fx, 1, DateTime.UtcNow.AddDays(3));
        await AddAsync(fx, 2, DateTime.UtcNow.AddDays(-3), BookingStatus.Completed);
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var dtos = (await svc.GetCustomerBookingsAsync(100)).ToDictionary(b => b.Id);

        Assert.Equal(open.StartTime.AddHours(-24), dtos[1].ChangeableUntil);
        Assert.Null(dtos[2].ChangeableUntil);
    }

    // ── Rescheduling ─────────────────────────────────────────────────────────

    [Fact]
    public async Task Reschedule_MovesTimeAndStaysConfirmed()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, At(DayAfterTomorrow, 10));
        var svc = new BookingService(fx.Uow, fx.Mapper);

        // Overlaps its own old slot: the booking must not block itself.
        var moved = await svc.RescheduleBookingAsync(1, 100, new RescheduleBookingDto(At(DayAfterTomorrow, 10, 30), 1, "Silver hatchback"));

        Assert.Equal(At(DayAfterTomorrow, 10, 30), moved.StartTime);
        Assert.Equal(At(DayAfterTomorrow, 11, 30), moved.EndTime);
        Assert.Equal("Confirmed", moved.Status);
        Assert.Equal(1, moved.EmployeeId);
        Assert.Equal("Silver hatchback", moved.Notes);
        Assert.Equal(49.99m, moved.PackagePrice);
    }

    [Fact]
    public async Task WithAutoConfirmOff_NewAndChangedBookingsWaitForConfirmation()
    {
        using var fx = await BuildAsync();
        var shop = new ShopSettings { AutoConfirmBookings = false };
        var svc = new BookingService(fx.Uow, fx.Mapper, shop);

        var booking = await svc.CreateBookingAsync(100, new CreateBookingDto(1, At(DayAfterTomorrow, 10), 1, null));
        Assert.Equal("Pending", booking.Status);
        Assert.Contains("Please confirm it.", fx.Ctx.Notifications.Single(n => n.UserId == 1).Message);

        Assert.Equal("Confirmed", (await svc.UpdateBookingStatusAsync(booking.Id, BookingStatus.Confirmed, 1, UserRole.Employee))!.Status);
        var moved = await svc.RescheduleBookingAsync(booking.Id, 100, new RescheduleBookingDto(At(DayAfterTomorrow, 14), 1, null));
        Assert.Equal("Pending", moved.Status);
    }

    [Fact]
    public async Task WithAutoConfirmOn_NoConfirmationIsRequested()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var custom = await svc.CreateCustomBookingAsync(100, new CreateCustomBookingDto(
            At(DayAfterTomorrow, 10), 1, 60, "Clean the engine bay", null, null));

        Assert.Equal("Confirmed", custom.Status);
        var note = fx.Ctx.Notifications.Single(n => n.UserId == 1);
        Assert.DoesNotContain("confirm", note.Message);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.UpdateBookingStatusAsync(custom.Id, BookingStatus.Confirmed, 1, UserRole.Employee));
    }

    [Fact]
    public async Task Reschedule_ToABusyEmployee_Throws()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, At(DayAfterTomorrow, 10));
        await AddAsync(fx, 2, At(DayAfterTomorrow, 14), employeeId: 2, customerId: 101);
        var svc = new BookingService(fx.Uow, fx.Mapper);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RescheduleBookingAsync(1, 100, new RescheduleBookingDto(At(DayAfterTomorrow, 14), 2, null)));
    }

    [Fact]
    public async Task Reschedule_SomeoneElsesBookingOrInsideCutoff_Throws()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, At(DayAfterTomorrow, 10));
        await AddAsync(fx, 2, DateTime.UtcNow.AddHours(10));
        var svc = new BookingService(fx.Uow, fx.Mapper);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            svc.RescheduleBookingAsync(1, 101, new RescheduleBookingDto(At(DayAfterTomorrow, 11), null, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RescheduleBookingAsync(2, 100, new RescheduleBookingDto(At(DayAfterTomorrow, 11), null, null)));
    }

    [Fact]
    public async Task Reschedule_CustomServiceToAnotherEmployee_RepricesLabor()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);
        var booking = await svc.CreateCustomBookingAsync(100, new CreateCustomBookingDto(
            At(DayAfterTomorrow, 10), 1, 120, "Polish and seal the paint", null, null));
        Assert.Equal(60m, booking.PackagePrice); // Alice: 2 h × $30

        var moved = await svc.RescheduleBookingAsync(booking.Id, 100, new RescheduleBookingDto(At(DayAfterTomorrow, 14), 2, null));

        Assert.Equal(2, moved.EmployeeId);
        Assert.Equal(50m, moved.LaborCost);       // Bob: 2 h × $25
        Assert.Equal(50m, moved.PackagePrice);
    }

    [Fact]
    public async Task RescheduleSlots_IncludeTheBookingsOwnTime()
    {
        using var fx = await BuildAsync();
        await AddAsync(fx, 1, At(DayAfterTomorrow, 10));
        await AddAsync(fx, 2, At(DayAfterTomorrow, 10), employeeId: 2, customerId: 101);
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var slots = await svc.GetRescheduleSlotsAsync(1, 100, DayAfterTomorrow);
        var ten = slots.Single(s => s.StartTime == At(DayAfterTomorrow, 10));

        Assert.Equal(new[] { 1 }, ten.AvailableEmployees.Select(e => e.Id));
    }

    // ── Dashboard ────────────────────────────────────────────────────────────

    [Fact]
    public async Task Dashboard_CountsRevenueByCompletionAndSeparatesNewFromScheduled()
    {
        using var fx = await BuildAsync();
        var now = DateTime.UtcNow;
        // Completed today although the appointment is booked next month.
        var early = await AddAsync(fx, 1, now.AddMonths(1), BookingStatus.Completed);
        early.CompletedAt = now;
        // Appointment today, booked two days ago.
        await AddAsync(fx, 2, now.AddMinutes(1));
        // Booked today for later in the week.
        var fresh = await AddAsync(fx, 3, now.AddDays(4), BookingStatus.Pending);
        fresh.CreatedAt = now;
        await fx.Ctx.SaveChangesAsync();
        var shop = new ShopSettings(TimeZoneInfo.Utc);

        var summary = await new DashboardService(fx.Uow, fx.Mapper, shop).GetAdminSummaryAsync();

        Assert.Equal(1, summary.CompletedThisMonth);
        Assert.Equal(49.99m, summary.RevenueThisMonth);
        Assert.Equal(1, summary.NewBookingsToday);
        if (now.AddMinutes(1).Date == now.Date)
            Assert.Equal(1, summary.TodayBookings);
    }
}
