using AutoShine.Models.Entities;
using AutoShine.Models.Enums;
using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.DTOs.Inventory;
using AutoShine.Service.DTOs.Schedules;
using AutoShine.Service.DTOs.Users;
using AutoShine.Service.Implementations;
using AutoShine.UnitTests.Helpers;
using Xunit;

namespace AutoShine.UnitTests.ServiceTests;

/// <summary>Leave requests and approval, moving bookings when staff become unavailable, and custom services.</summary>
public class LeaveAndCustomServiceTests
{
    private static readonly DateOnly Tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
    private static DateTime TomorrowDate => Tomorrow.ToDateTime(TimeOnly.MinValue);

    private static DateTime TomorrowAt(int hour) =>
        DateTime.SpecifyKind(Tomorrow.ToDateTime(new TimeOnly(hour, 0)), DateTimeKind.Utc);

    /// <summary>Employees 1 (Alice, $30/h) and 2 (Bob, shop default $25/h) work every day 09–17; customer 100; package 1 (60 min).</summary>
    private static async Task<ServiceFixture> BuildAsync(bool secondEmployee = true)
    {
        var fx = new ServiceFixture();
        var alice = Seed.Employee(1);
        alice.HourlyRate = 30m;
        fx.Ctx.Users.AddRange(alice, Seed.Customer(100));
        fx.Ctx.EmployeeScheduleTemplates.Add(Seed.Template(1, 1, workingDays: 0b1111111));
        if (secondEmployee)
        {
            fx.Ctx.Users.Add(Seed.Employee(2, "Bob", "Brown"));
            fx.Ctx.EmployeeScheduleTemplates.Add(Seed.Template(2, 2, workingDays: 0b1111111));
        }
        fx.Ctx.Packages.Add(Seed.Package(1, durationMin: 60));

        var wax = Seed.InventoryItem(1, stock: 10);
        wax.UnitPrice = 15m;
        var filter = Seed.InventoryItem(2, stock: 3);
        filter.UnitPrice = 12m;
        var soap = Seed.InventoryItem(3, stock: 50); // no price: not offered to customers
        fx.Ctx.InventoryItems.AddRange(wax, filter, soap);

        await fx.Ctx.SaveChangesAsync();
        return fx;
    }

    private static async Task<Booking> AddBookingAsync(ServiceFixture fx, int id, int employeeId, int hour,
        BookingStatus status = BookingStatus.Confirmed)
    {
        var booking = Seed.Booking(id, 100, employeeId, 1, status, TomorrowAt(hour));
        fx.Ctx.Bookings.Add(booking);
        await fx.Ctx.SaveChangesAsync();
        return booking;
    }

    /// <summary>Jobs can only start at their booked time, so tests that run a job move it to now.</summary>
    private static async Task MoveToNowAsync(ServiceFixture fx, int bookingId)
    {
        var b = (await fx.Uow.Bookings.GetByIdAsync(bookingId))!;
        var length = b.EndTime - b.StartTime;
        b.StartTime = DateTime.UtcNow.AddMinutes(-1);
        b.EndTime = b.StartTime + length;
        await fx.Ctx.SaveChangesAsync();
    }

    private static async Task<List<int>> FreeAtAsync(ServiceFixture fx, int hour)
    {
        var slots = await new BookingService(fx.Uow, fx.Mapper)
            .GetAvailableSlotsAsync(new AvailableSlotsRequestDto(1, Tomorrow));
        return slots.FirstOrDefault(s => s.StartTime == TomorrowAt(hour))?.AvailableEmployees.Select(e => e.Id).ToList()
            ?? new List<int>();
    }

    // ── Leave requests ───────────────────────────────────────────────────────

    [Fact]
    public async Task RequestLeave_IsPendingAndDoesNotBlockBookingsYet()
    {
        using var fx = await BuildAsync();
        await AddBookingAsync(fx, 1, 1, 10);
        var svc = new ScheduleService(fx.Uow, fx.Mapper);

        var leave = await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate, TomorrowDate.AddDays(2), "Family trip"));

        Assert.Equal("Pending", leave.Status);
        Assert.Equal(3, leave.Days);
        Assert.Equal(1, leave.OpenBookings);
        Assert.Contains(1, await FreeAtAsync(fx, 12));
        Assert.Equal(1, await svc.CountPendingRequestsAsync());
    }

    [Fact]
    public async Task ApproveLeave_RemovesEmployeeAndMovesTheirBookings()
    {
        using var fx = await BuildAsync();
        var booking = await AddBookingAsync(fx, 1, 1, 10);
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        var request = await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate, null, null));

        var approved = await svc.ApproveLeaveAsync(request.Id, new ReviewLeaveDto("Enjoy"));

        Assert.Equal("Approved", approved!.Status);
        Assert.Equal("Enjoy", approved.ReviewNote);
        Assert.Equal(new ScheduleImpactDto(1, 0), approved.Impact);
        Assert.Equal(2, (await fx.Uow.Bookings.GetByIdAsync(booking.Id))!.EmployeeId);
        Assert.DoesNotContain(1, await FreeAtAsync(fx, 12));
    }

    [Fact]
    public async Task ApproveLeave_WithNobodyFree_FlagsBookingForAttention()
    {
        using var fx = await BuildAsync(secondEmployee: false);
        await AddBookingAsync(fx, 1, 1, 10);
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        var request = await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate, null, null));

        var approved = await svc.ApproveLeaveAsync(request.Id, new ReviewLeaveDto(null));

        Assert.Equal(new ScheduleImpactDto(0, 1), approved!.Impact);
        var flagged = await new BookingService(fx.Uow, fx.Mapper).GetBookingsNeedingAttentionAsync();
        Assert.Equal(1, Assert.Single(flagged).Id);
    }

    [Fact]
    public async Task RejectLeave_KeepsAvailabilityAndCannotBeDecidedTwice()
    {
        using var fx = await BuildAsync();
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        var request = await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate, null, null));

        var rejected = await svc.RejectLeaveAsync(request.Id, new ReviewLeaveDto("Busy week"));

        Assert.Equal("Rejected", rejected!.Status);
        Assert.Contains(1, await FreeAtAsync(fx, 10));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ApproveLeaveAsync(request.Id, new ReviewLeaveDto(null)));
        // A rejected request doesn't stop the employee asking again.
        await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate, null, null));
    }

    [Fact]
    public async Task MultiDayLeave_BlocksEveryDayInTheRange()
    {
        using var fx = await BuildAsync();
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        await svc.CreateLeaveAsync(new CreateLeaveDto(1, TomorrowDate, TomorrowDate.AddDays(2), null));

        Assert.True(await fx.Uow.Schedules.IsOnLeaveAsync(1, DateTime.SpecifyKind(TomorrowDate.AddDays(1), DateTimeKind.Utc)));
        Assert.False(await fx.Uow.Schedules.IsOnLeaveAsync(1, DateTime.SpecifyKind(TomorrowDate.AddDays(3), DateTimeKind.Utc)));
    }

    [Theory]
    [InlineData(-1, 0)]   // starts in the past
    [InlineData(2, 1)]    // ends before it starts
    [InlineData(1, 61)]   // longer than 60 days
    public async Task RequestLeave_InvalidPeriod_Throws(int startOffset, int endOffset)
    {
        using var fx = await BuildAsync();
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        var today = DateTime.UtcNow.Date;

        await Assert.ThrowsAsync<ArgumentException>(() =>
            svc.RequestLeaveAsync(1, new LeaveRequestDto(today.AddDays(startOffset), today.AddDays(endOffset), null)));
    }

    [Fact]
    public async Task RequestLeave_OverlappingExisting_Throws()
    {
        using var fx = await BuildAsync();
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate, TomorrowDate.AddDays(3), null));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate.AddDays(2), TomorrowDate.AddDays(5), null)));
    }

    [Fact]
    public async Task WithdrawLeave_OnlyOwnPendingRequests()
    {
        using var fx = await BuildAsync();
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        var mine = await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate, null, null));
        var approved = await svc.CreateLeaveAsync(new CreateLeaveDto(1, TomorrowDate.AddDays(5), null, null));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => svc.WithdrawLeaveRequestAsync(mine.Id, 2));
        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.WithdrawLeaveRequestAsync(approved.Id, 1));
        Assert.True(await svc.WithdrawLeaveRequestAsync(mine.Id, 1));
        Assert.Null(await fx.Uow.Schedules.GetLeaveByIdAsync(mine.Id));
    }

    [Fact]
    public async Task Overview_ShowsTwoWeeksWithLeaveAndBookings()
    {
        using var fx = await BuildAsync();
        await AddBookingAsync(fx, 1, 1, 10);
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        await svc.RequestLeaveAsync(1, new LeaveRequestDto(TomorrowDate.AddDays(1), null, null));

        var overview = (await svc.GetOverviewAsync(1))!;
        var days = overview.Days.ToList();

        Assert.Equal(ScheduleService.OverviewDays, days.Count);
        var tomorrow = days.Single(d => d.Date == Tomorrow);
        Assert.True(tomorrow.Working);
        Assert.Equal(1, tomorrow.Bookings);
        Assert.Equal(new TimeSpan(9, 0, 0), tomorrow.WorkStartTime);
        var leaveDay = days.Single(d => d.Date == Tomorrow.AddDays(1));
        Assert.Equal("Pending", leaveDay.LeaveStatus);
        Assert.True(leaveDay.Working); // still working until approved
        Assert.Single(overview.Leaves);
    }

    // ── Moving bookings when staff become unavailable ────────────────────────

    [Fact]
    public async Task DeleteTemplate_MovesBookingsToAnotherEmployee()
    {
        using var fx = await BuildAsync();
        var booking = await AddBookingAsync(fx, 1, 1, 10);
        var svc = new ScheduleService(fx.Uow, fx.Mapper);

        var impact = await svc.DeleteTemplateAsync(1);

        Assert.Equal(new ScheduleImpactDto(1, 0), impact);
        Assert.Equal(2, (await fx.Uow.Bookings.GetByIdAsync(booking.Id))!.EmployeeId);
    }

    [Fact]
    public async Task ShorterHours_MoveOnlyBookingsOutsideTheNewHours()
    {
        using var fx = await BuildAsync();
        var morning = await AddBookingAsync(fx, 1, 1, 10);
        var afternoon = await AddBookingAsync(fx, 2, 1, 15);
        var svc = new ScheduleService(fx.Uow, fx.Mapper);
        var t = (await fx.Uow.Schedules.GetTemplateByIdAsync(1))!;

        var updated = await svc.UpdateTemplateAsync(1, new CreateScheduleTemplateDto(
            1, t.StartDate, t.EndDate, t.WorkingDays, new TimeSpan(9, 0, 0), new TimeSpan(13, 0, 0), null, null));

        Assert.Equal(new ScheduleImpactDto(1, 0), updated!.Impact);
        Assert.Equal(1, (await fx.Uow.Bookings.GetByIdAsync(morning.Id))!.EmployeeId);
        Assert.Equal(2, (await fx.Uow.Bookings.GetByIdAsync(afternoon.Id))!.EmployeeId);
    }

    [Fact]
    public async Task DeactivatingEmployee_MovesTheirUpcomingBookings()
    {
        using var fx = await BuildAsync();
        var booking = await AddBookingAsync(fx, 1, 1, 10, BookingStatus.Pending);
        var svc = new UserService(fx.Uow, fx.Mapper);

        await svc.DeleteUserAsync(1);

        Assert.Equal(2, (await fx.Uow.Bookings.GetByIdAsync(booking.Id))!.EmployeeId);
    }

    [Fact]
    public async Task Reassign_OffersFreeEmployeesAndRejectsBusyOnes()
    {
        using var fx = await BuildAsync();
        fx.Ctx.Users.Add(Seed.Employee(3, "Cara", "Diaz"));
        fx.Ctx.EmployeeScheduleTemplates.Add(Seed.Template(3, 3, workingDays: 0b1111111));
        await fx.Ctx.SaveChangesAsync();
        var booking = await AddBookingAsync(fx, 1, 1, 10);
        await AddBookingAsync(fx, 2, 3, 10); // Cara is busy at 10
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var options = (await svc.GetReassignOptionsAsync(booking.Id)).Select(e => e.Id).ToList();
        Assert.Equal(new[] { 2 }, options);

        await Assert.ThrowsAsync<InvalidOperationException>(() => svc.ReassignBookingAsync(booking.Id, 3));
        var moved = await svc.ReassignBookingAsync(booking.Id, 2);
        Assert.Equal(2, moved.EmployeeId);
        Assert.Equal("Bob Brown", moved.EmployeeName);
    }

    // ── Custom services ──────────────────────────────────────────────────────

    [Fact]
    public async Task CustomParts_OnlyPricedItemsInStock()
    {
        using var fx = await BuildAsync();
        var empty = Seed.InventoryItem(4, stock: 0);
        empty.UnitPrice = 5m;
        fx.Ctx.InventoryItems.Add(empty);
        await fx.Ctx.SaveChangesAsync();

        var parts = (await new BookingService(fx.Uow, fx.Mapper).GetCustomPartsAsync()).Select(p => p.Id).ToList();

        Assert.Equal(new[] { 1, 2 }, parts);
    }

    [Fact]
    public async Task Quote_AddsPartsToLaborAcrossEmployeeRates()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var quote = await svc.QuoteCustomServiceAsync(new CustomQuoteRequestDto(90,
            new List<CustomPartDto> { new(1, 2), new(2, 1) }));

        Assert.Equal(42m, quote.PartsCost);        // 2 × 15 + 12
        Assert.Equal(37.50m, quote.MinLaborCost);  // Bob: 1.5 h × $25 (shop default)
        Assert.Equal(45m, quote.MaxLaborCost);     // Alice: 1.5 h × $30
        Assert.Equal(79.50m, quote.MinTotal);
        Assert.Equal(87m, quote.MaxTotal);
    }

    [Fact]
    public async Task CustomBooking_PricesLaborForTheAssignedEmployeeAndStaysOffTheCatalogue()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var booking = await svc.CreateCustomBookingAsync(100, new CreateCustomBookingDto(
            TomorrowAt(10), 1, 120, "Replace wiper blades and polish headlights",
            new List<CustomPartDto> { new(1, 1) }, "Blue hatchback"));

        Assert.True(booking.IsCustom);
        Assert.Null(booking.PackageId);
        Assert.Equal(BookingService.CustomServiceName, booking.PackageName);
        Assert.Equal(60m, booking.LaborCost);      // 2 h × $30
        Assert.Equal(15m, booking.PartsCost);
        Assert.Equal(75m, booking.PackagePrice);
        Assert.Equal(TomorrowAt(12), booking.EndTime);
        var item = Assert.Single(booking.Items!);
        Assert.Equal("Item 1", item.ItemName);
        Assert.Single(fx.Ctx.Packages);           // no package was created

        // The customer sees it, other customers' lists don't.
        Assert.Single(await svc.GetCustomerBookingsAsync(100));
        Assert.Empty(await svc.GetCustomerBookingsAsync(101));
    }

    [Fact]
    public async Task CustomBooking_BlocksTheEmployeeForItsDuration()
    {
        using var fx = await BuildAsync(secondEmployee: false);
        var svc = new BookingService(fx.Uow, fx.Mapper);
        await svc.CreateCustomBookingAsync(100, new CreateCustomBookingDto(
            TomorrowAt(10), null, 90, "Check the brakes", null, null));

        Assert.Empty(await FreeAtAsync(fx, 11));
        Assert.Contains(1, await FreeAtAsync(fx, 12));
    }

    [Fact]
    public async Task CompletingCustomBooking_DeductsItsParts()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);
        var booking = await svc.CreateCustomBookingAsync(100, new CreateCustomBookingDto(
            TomorrowAt(10), 1, 60, "Full wax", new List<CustomPartDto> { new(1, 3), new(2, 2) }, null));
        await MoveToNowAsync(fx, booking.Id);

        foreach (var status in new[] { BookingStatus.InProgress, BookingStatus.Completed })
            await svc.UpdateBookingStatusAsync(booking.Id, status, 1, UserRole.Employee);

        Assert.Equal(7, (await fx.Uow.Inventory.GetByIdAsync(1))!.CurrentStock);
        Assert.Equal(1, (await fx.Uow.Inventory.GetByIdAsync(2))!.CurrentStock);
    }

    [Fact]
    public async Task CompletingPackageBooking_DeductsItsSupplies()
    {
        using var fx = await BuildAsync();
        fx.Ctx.PackageItems.Add(new PackageItem { PackageId = 1, InventoryItemId = 3, QuantityRequired = 4 });
        await fx.Ctx.SaveChangesAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);
        var booking = await svc.CreateBookingAsync(100, new CreateBookingDto(1, TomorrowAt(10), null, null));
        await MoveToNowAsync(fx, booking.Id);

        foreach (var status in new[] { BookingStatus.InProgress, BookingStatus.Completed })
            await svc.UpdateBookingStatusAsync(booking.Id, status, booking.EmployeeId!.Value, UserRole.Employee);

        Assert.Equal(46, (await fx.Uow.Inventory.GetByIdAsync(3))!.CurrentStock);
    }

    [Fact]
    public async Task PackageWithAnEmptyItem_IsOutOfStock()
    {
        using var fx = await BuildAsync();
        (await fx.Uow.Inventory.GetByIdAsync(3))!.CurrentStock = 0;
        fx.Ctx.PackageItems.Add(new PackageItem { PackageId = 1, InventoryItemId = 3, QuantityRequired = 1 });
        await fx.Ctx.SaveChangesAsync();

        Assert.False((await new PackageService(fx.Uow, fx.Mapper).GetPackageByIdAsync(1))!.IsInStock);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new BookingService(fx.Uow, fx.Mapper).CreateBookingAsync(100, new CreateBookingDto(1, TomorrowAt(10), null, null)));
    }

    [Fact]
    public async Task Slots_ForCustomDuration_CarryEachEmployeesLaborCost()
    {
        using var fx = await BuildAsync();
        var slots = await new BookingService(fx.Uow, fx.Mapper)
            .GetAvailableSlotsAsync(new AvailableSlotsRequestDto(null, Tomorrow, 60));

        var ten = slots.Single(s => s.StartTime == TomorrowAt(10));
        Assert.Equal(TomorrowAt(11), ten.EndTime);
        Assert.Equal(30m, ten.AvailableEmployees.Single(e => e.Id == 1).LaborCost);
        Assert.Equal(25m, ten.AvailableEmployees.Single(e => e.Id == 2).LaborCost);
    }

    public static IEnumerable<object[]> InvalidCustomRequests() => new[]
    {
        new object[] { 45, "Wash and wax", null!, typeof(ArgumentException) },                                     // not half-hour steps
        new object[] { 600, "Wash and wax", null!, typeof(ArgumentException) },                                    // too long
        new object[] { 60, "Wax", null!, typeof(ArgumentException) },                                              // description too short
        new object[] { 60, "Wash and wax", new List<CustomPartDto> { new(3, 1) }, typeof(InvalidOperationException) },   // not offered
        new object[] { 60, "Wash and wax", new List<CustomPartDto> { new(2, 5) }, typeof(InvalidOperationException) },   // only 3 in stock
        new object[] { 60, "Wash and wax", new List<CustomPartDto> { new(1, 1), new(1, 2) }, typeof(ArgumentException) }, // listed twice
        new object[] { 60, "Wash and wax", new List<CustomPartDto> { new(99, 1) }, typeof(KeyNotFoundException) },
    };

    [Theory]
    [MemberData(nameof(InvalidCustomRequests))]
    public async Task CustomBooking_InvalidRequest_Throws(int minutes, string description, List<CustomPartDto>? parts, Type expected)
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var ex = await Record.ExceptionAsync(() => svc.CreateCustomBookingAsync(100,
            new CreateCustomBookingDto(TomorrowAt(10), null, minutes, description, parts, null)));

        Assert.IsType(expected, ex);
        Assert.Empty(fx.Ctx.Bookings);
    }

    // ── Prices and rates ─────────────────────────────────────────────────────

    [Fact]
    public async Task InventoryItem_UsedInCustomBooking_CannotBeDeleted()
    {
        using var fx = await BuildAsync();
        await new BookingService(fx.Uow, fx.Mapper).CreateCustomBookingAsync(100, new CreateCustomBookingDto(
            TomorrowAt(10), null, 60, "Wash and wax", new List<CustomPartDto> { new(1, 1) }, null));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new InventoryService(fx.Uow, fx.Mapper).DeleteItemAsync(1));
    }

    [Fact]
    public async Task InventoryItem_StoresUnitPrice()
    {
        using var fx = new ServiceFixture();
        var svc = new InventoryService(fx.Uow, fx.Mapper);

        var item = await svc.CreateItemAsync(new CreateInventoryItemDto("Tyre Shine", null, 5, 1, "bottles", 8.499m));

        Assert.Equal(8.50m, item.UnitPrice);
        await Assert.ThrowsAsync<ArgumentException>(() =>
            svc.UpdateItemAsync(item.Id, new UpdateInventoryItemDto("Tyre Shine", 5, 1, "bottles", -1m)));
    }

    [Fact]
    public async Task HourlyRate_IsKeptForEmployeesOnly()
    {
        using var fx = new ServiceFixture();
        var svc = new UserService(fx.Uow, fx.Mapper);

        var employee = await svc.CreateUserAsync(new CreateUserDto("Eve", "Stone", "eve@test.com", "Password1!", "555-0101", UserRole.Employee, 32m));
        var customer = await svc.CreateUserAsync(new CreateUserDto("Ian", "Moss", "ian@test.com", "Password1!", "555-0102", UserRole.Customer, 32m));

        Assert.Equal(32m, employee.HourlyRate);
        Assert.Null(customer.HourlyRate);
    }
}
