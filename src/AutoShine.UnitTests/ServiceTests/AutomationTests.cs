using AutoShine.Models.Entities;
using AutoShine.Models.Enums;
using AutoShine.Service.Common;
using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.DTOs.Inventory;
using AutoShine.Service.DTOs.Schedules;
using AutoShine.Service.Implementations;
using AutoShine.UnitTests.Helpers;
using Xunit;

namespace AutoShine.UnitTests.ServiceTests;

/// <summary>Price snapshots, stock checks, ratings, auto-cancel, SKU/units, restock, leave warnings, dashboard.</summary>
public class AutomationTests
{
    private static readonly DateOnly Tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));

    private static DateTime TomorrowAt(int hour) =>
        DateTime.SpecifyKind(Tomorrow.ToDateTime(new TimeOnly(hour, 0)), DateTimeKind.Utc);

    private static async Task<ServiceFixture> BuildAsync()
    {
        var fx = new ServiceFixture();
        fx.Ctx.Users.AddRange(Seed.Employee(1), Seed.Customer(100));
        fx.Ctx.Packages.Add(Seed.Package(1, durationMin: 60));
        fx.Ctx.EmployeeScheduleTemplates.Add(Seed.Template(1, 1, workingDays: 0b1111111));
        await fx.Ctx.SaveChangesAsync();
        return fx;
    }

    // ── Bookings ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateBooking_KeepsPriceWhenPackagePriceChangesLater()
    {
        using var fx = await BuildAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);
        var booking = await svc.CreateBookingAsync(100, new CreateBookingDto(1, TomorrowAt(10), null, null));

        (await fx.Uow.Packages.GetByIdAsync(1))!.Price = 999m;
        await fx.Ctx.SaveChangesAsync();

        Assert.Equal(49.99m, booking.PackagePrice);
        Assert.Equal(49.99m, (await svc.GetBookingByIdAsync(booking.Id))!.PackagePrice);
    }

    [Fact]
    public async Task OutOfStockPackage_CannotBeBookedOrQueried()
    {
        using var fx = await BuildAsync();
        fx.Ctx.InventoryItems.Add(Seed.InventoryItem(1, stock: 0));
        fx.Ctx.PackageItems.Add(new PackageItem { PackageId = 1, InventoryItemId = 1, QuantityRequired = 1 });
        await fx.Ctx.SaveChangesAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.CreateBookingAsync(100, new CreateBookingDto(1, TomorrowAt(10), null, null)));
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            svc.GetAvailableSlotsAsync(new AvailableSlotsRequestDto(1, Tomorrow)));
    }

    [Fact]
    public async Task PackageDto_ReportsStockStatus()
    {
        using var fx = await BuildAsync();
        fx.Ctx.InventoryItems.Add(Seed.InventoryItem(1, stock: 2));
        fx.Ctx.PackageItems.Add(new PackageItem { PackageId = 1, InventoryItemId = 1, QuantityRequired = 3 });
        await fx.Ctx.SaveChangesAsync();
        var svc = new PackageService(fx.Uow, fx.Mapper);

        Assert.False((await svc.GetPackageByIdAsync(1))!.IsInStock);
    }

    [Fact]
    public async Task Slots_IncludeEmployeeRating()
    {
        using var fx = await BuildAsync();
        fx.Ctx.Bookings.AddRange(
            Seed.Booking(10, 100, 1, 1, BookingStatus.Completed, DateTime.UtcNow.AddDays(-3)),
            Seed.Booking(11, 100, 1, 1, BookingStatus.Completed, DateTime.UtcNow.AddDays(-2)));
        await fx.Ctx.SaveChangesAsync();
        fx.Ctx.Reviews.AddRange(Seed.Review(1, 10, 100, 1, rating: 5), Seed.Review(2, 11, 100, 1, rating: 4));
        await fx.Ctx.SaveChangesAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);

        var employee = (await svc.GetAvailableSlotsAsync(new AvailableSlotsRequestDto(1, Tomorrow)))
            .First().AvailableEmployees.Single();

        Assert.Equal(4.5, employee.AverageRating);
        Assert.Equal(2, employee.ReviewCount);
    }

    [Fact]
    public async Task CancelExpiredPending_OnlyCancelsPendingBookingsThatHaveEnded()
    {
        using var fx = await BuildAsync();
        fx.Ctx.Bookings.AddRange(
            Seed.Booking(1, 100, 1, 1, BookingStatus.Pending, DateTime.UtcNow.AddHours(-3)),   // expired
            Seed.Booking(2, 100, 1, 1, BookingStatus.Confirmed, DateTime.UtcNow.AddHours(-3)), // confirmed: keep
            Seed.Booking(3, 100, 1, 1, BookingStatus.Pending, DateTime.UtcNow.AddHours(2)));   // future: keep
        await fx.Ctx.SaveChangesAsync();
        var svc = new BookingService(fx.Uow, fx.Mapper);

        Assert.Equal(1, await svc.CancelExpiredPendingBookingsAsync());
        Assert.Equal(BookingStatus.Cancelled, (await fx.Uow.Bookings.GetByIdAsync(1))!.Status);
        Assert.Equal(BookingStatus.Confirmed, (await fx.Uow.Bookings.GetByIdAsync(2))!.Status);
        Assert.Equal(BookingStatus.Pending, (await fx.Uow.Bookings.GetByIdAsync(3))!.Status);
    }

    // ── Inventory ────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateItem_WithoutSku_GeneratesUniqueSku()
    {
        using var fx = new ServiceFixture();
        var svc = new InventoryService(fx.Uow, fx.Mapper);

        var first = await svc.CreateItemAsync(new CreateInventoryItemDto("Car Wash Soap", null, 5, 1, "liters"));
        var second = await svc.CreateItemAsync(new CreateInventoryItemDto("Car wash soap", "", 5, 1, "liters"));

        Assert.Equal("CAR-WASH-SOAP-001", first.SKU);
        Assert.Equal("CAR-WASH-SOAP-002", second.SKU);
    }

    [Fact]
    public async Task GetUnits_ReturnsCommonUnitsThenCustomOnes()
    {
        using var fx = new ServiceFixture();
        var svc = new InventoryService(fx.Uow, fx.Mapper);
        await svc.CreateItemAsync(new CreateInventoryItemDto("Polish", null, 5, 1, " Tubes "));
        await svc.CreateItemAsync(new CreateInventoryItemDto("Soap", null, 5, 1, "Liters"));

        var units = (await svc.GetUnitsAsync()).ToList();

        Assert.Equal("pieces", units[0]);
        Assert.Single(units, u => u == "liters");
        Assert.Equal("tubes", units[^1]);
    }

    [Fact]
    public async Task Restock_AddsQuantity()
    {
        using var fx = new ServiceFixture();
        await fx.SeedAsync(Seed.InventoryItem(1, stock: 3));
        var svc = new InventoryService(fx.Uow, fx.Mapper);

        var item = await svc.RestockAsync(1, 7);

        Assert.Equal(10, item!.CurrentStock);
        await Assert.ThrowsAsync<ArgumentException>(() => svc.RestockAsync(1, 0));
        Assert.Null(await svc.RestockAsync(999, 1));
    }

    // ── Schedules ────────────────────────────────────────────────────────────

    [Fact]
    public async Task CreateLeave_ReportsBookingsNobodyElseCanTake()
    {
        using var fx = await BuildAsync();
        fx.Ctx.Bookings.AddRange(
            Seed.Booking(1, 100, 1, 1, BookingStatus.Confirmed, TomorrowAt(10)),
            Seed.Booking(2, 100, 1, 1, BookingStatus.Cancelled, TomorrowAt(12)));
        await fx.Ctx.SaveChangesAsync();
        var svc = new ScheduleService(fx.Uow, fx.Mapper);

        var leave = await svc.CreateLeaveAsync(new CreateLeaveDto(1, Tomorrow.ToDateTime(TimeOnly.MinValue), null, null));

        Assert.Equal(new ScheduleImpactDto(0, 1), leave.Impact);
    }

    // ── Dashboard ────────────────────────────────────────────────────────────

    [Fact]
    public async Task AdminSummary_CountsTodayPendingAndMonthRevenue()
    {
        using var fx = await BuildAsync();
        var now = DateTime.UtcNow;
        var completed = Seed.Booking(1, 100, 1, 1, BookingStatus.Completed, now.AddMinutes(-90));
        completed.Price = 30m;
        completed.CompletedAt = now.AddMinutes(-30);
        fx.Ctx.Bookings.AddRange(completed, Seed.Booking(2, 100, 1, 1, BookingStatus.Pending, now.AddDays(2)));
        await fx.Ctx.SaveChangesAsync();
        var svc = new DashboardService(fx.Uow, fx.Mapper, new ShopSettings(TimeZoneInfo.Utc));

        var summary = await svc.GetAdminSummaryAsync();

        Assert.Equal(2, summary.TotalUsers);
        Assert.Equal(2, summary.TotalBookings);
        Assert.Equal(1, summary.PendingBookings);
        Assert.Equal(1, summary.ActivePackages);
        Assert.Equal(2, summary.RecentBookings.Count());
        // The completed booking counts towards this month unless the test runs in the first 30 minutes of a month.
        if (now.AddMinutes(-30).Month == now.Month)
        {
            Assert.Equal(1, summary.CompletedThisMonth);
            Assert.Equal(30m, summary.RevenueThisMonth);
        }
    }
}
