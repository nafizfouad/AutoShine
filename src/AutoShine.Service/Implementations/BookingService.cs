using MapsterMapper;
using AutoShine.Models.Entities;
using AutoShine.Models.Enums;
using AutoShine.Repository.Interfaces;
using AutoShine.Service.Common;
using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.DTOs.Common;
using AutoShine.Service.DTOs.Inventory;
using AutoShine.Service.DTOs.Schedules;
using AutoShine.Service.Interfaces;

namespace AutoShine.Service.Implementations;

public class BookingService : IBookingService
{
    private static readonly TimeSpan SlotInterval = TimeSpan.FromMinutes(30);

    public const string CustomServiceName = "Custom service";
    public const int MinCustomMinutes = 30;
    public const int MaxCustomMinutes = 480;
    private const int MaxCustomParts = 20;
    private const int MaxPartQuantity = 100;

    private const string ListIncludes = "Customer,Employee,Package,Review,Items.InventoryItem";

    // The only forward transitions allowed through the status endpoint.
    private static readonly Dictionary<BookingStatus, BookingStatus> NextStatus = new()
    {
        [BookingStatus.Pending] = BookingStatus.Confirmed,
        [BookingStatus.Confirmed] = BookingStatus.InProgress,
        [BookingStatus.InProgress] = BookingStatus.Completed,
    };

    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly ShopSettings _shop;
    private readonly INotificationService _notify;

    public BookingService(IUnitOfWork unitOfWork, IMapper mapper, ShopSettings? shop = null, INotificationService? notify = null)
    {
        _unitOfWork = unitOfWork;
        _mapper = mapper;
        _shop = shop ?? new ShopSettings();
        _notify = notify ?? new NotificationService(unitOfWork);
    }

    public async Task<PagedResult<BookingDto>> GetAllBookingsAsync(int page, int pageSize, BookingStatus? status = null)
    {
        (page, pageSize) = Paging.Normalize(page, pageSize);

        var (items, total) = await _unitOfWork.Bookings.GetPagedAsync(
            page, pageSize,
            filter: b => status == null || b.Status == status,
            orderBy: q => q.OrderByDescending(b => b.StartTime),
            includeProperties: ListIncludes);

        return new PagedResult<BookingDto>
        {
            Items = ToDtos(items),
            TotalCount = total,
            Page = page,
            PageSize = pageSize
        };
    }

    public async Task<IEnumerable<BookingDto>> GetCustomerBookingsAsync(int customerId)
    {
        var bookings = await _unitOfWork.Bookings.GetBookingsByCustomerAsync(customerId);
        return ToDtos(bookings);
    }

    public async Task<IEnumerable<BookingDto>> GetEmployeeBookingsAsync(int employeeId)
    {
        var bookings = await _unitOfWork.Bookings.GetBookingsByEmployeeAsync(employeeId);
        return ToDtos(bookings);
    }

    public async Task<BookingDto?> GetBookingByIdAsync(int bookingId)
    {
        var booking = await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId);
        return booking == null ? null : ToDto(booking);
    }

    public async Task<BookingDto> CreateBookingAsync(int customerId, CreateBookingDto dto)
    {
        var package = await _unitOfWork.Packages.GetPackageWithItemsAsync(dto.PackageId)
            ?? throw new KeyNotFoundException("Package not found.");
        EnsureBookable(package);

        var notes = CleanNotes(dto.Notes);
        var startTime = FutureStart(dto.StartTime);
        var endTime = startTime.AddMinutes(package.EstimatedDurationMinutes);
        var employeeId = await AssignEmployeeAsync(startTime, endTime, dto.PreferredEmployeeId);

        var booking = new Booking
        {
            CustomerId = customerId,
            EmployeeId = employeeId,
            EmployeeChosenByCustomer = dto.PreferredEmployeeId != null,
            PackageId = dto.PackageId,
            Price = package.Price,
            StartTime = startTime,
            EndTime = endTime,
            Status = InitialStatus,
            Notes = notes
        };

        await _unitOfWork.Bookings.AddAsync(booking);
        await _unitOfWork.SaveChangesAsync();
        return await AnnounceNewBookingAsync(booking.Id);
    }

    // ── Custom services ──────────────────────────────────────────────────────

    public async Task<IEnumerable<CustomPartOptionDto>> GetCustomPartsAsync()
    {
        var items = await _unitOfWork.Inventory.FindAsync(i => i.UnitPrice > 0 && i.CurrentStock > 0);
        return items
            .OrderBy(i => i.ItemName)
            .Select(i => new CustomPartOptionDto(i.Id, i.ItemName, i.Unit, i.UnitPrice, i.CurrentStock))
            .ToList();
    }

    public async Task<CustomQuoteDto> QuoteCustomServiceAsync(CustomQuoteRequestDto dto)
    {
        ValidateLaborMinutes(dto.LaborMinutes);
        var parts = await ResolvePartsAsync(dto.Parts);
        var partsCost = parts.Sum(p => p.Item.UnitPrice * p.Quantity);

        var rates = (await _unitOfWork.Users.GetByRoleAsync(UserRole.Employee))
            .Where(e => e.IsActive)
            .Select(_shop.HourlyRateOf)
            .DefaultIfEmpty(_shop.DefaultHourlyRate)
            .ToList();
        var minLabor = ShopSettings.LaborCost(rates.Min(), dto.LaborMinutes);
        var maxLabor = ShopSettings.LaborCost(rates.Max(), dto.LaborMinutes);

        return new CustomQuoteDto(
            dto.LaborMinutes, partsCost, minLabor, maxLabor,
            partsCost + minLabor, partsCost + maxLabor,
            parts.Select(ToItemDto).ToList());
    }

    public async Task<BookingDto> CreateCustomBookingAsync(int customerId, CreateCustomBookingDto dto)
    {
        ValidateLaborMinutes(dto.LaborMinutes);
        var description = dto.Description?.Trim() ?? string.Empty;
        if (description.Length < 5 || description.Length > 500)
            throw new ArgumentException("Describe the work needed in 5 to 500 characters.");

        var parts = await ResolvePartsAsync(dto.Parts);
        var notes = CleanNotes(dto.Notes);
        var startTime = FutureStart(dto.StartTime);
        var endTime = startTime.AddMinutes(dto.LaborMinutes);
        var employeeId = await AssignEmployeeAsync(startTime, endTime, dto.PreferredEmployeeId);
        var employee = (await _unitOfWork.Users.GetByIdAsync(employeeId))!;

        var labor = ShopSettings.LaborCost(_shop.HourlyRateOf(employee), dto.LaborMinutes);
        var partsCost = parts.Sum(p => p.Item.UnitPrice * p.Quantity);

        var booking = new Booking
        {
            CustomerId = customerId,
            EmployeeId = employeeId,
            EmployeeChosenByCustomer = dto.PreferredEmployeeId != null,
            PackageId = null,
            CustomDescription = description,
            LaborCost = labor,
            PartsCost = partsCost,
            Price = labor + partsCost,
            StartTime = startTime,
            EndTime = endTime,
            Status = InitialStatus,
            Notes = notes,
            Items = parts.Select(p => new BookingItem
            {
                InventoryItemId = p.Item.Id,
                Quantity = p.Quantity,
                UnitPrice = p.Item.UnitPrice
            }).ToList()
        };

        await _unitOfWork.Bookings.AddAsync(booking);
        await _unitOfWork.SaveChangesAsync();
        return await AnnounceNewBookingAsync(booking.Id);
    }

    // ── Status changes ───────────────────────────────────────────────────────

    public async Task<BookingDto?> UpdateBookingStatusAsync(
        int bookingId, BookingStatus newStatus, int actorUserId, UserRole actorRole)
    {
        var booking = await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId);
        if (booking == null) return null;

        var isAssignee = actorRole == UserRole.Employee && booking.EmployeeId == actorUserId;
        if (actorRole != UserRole.Admin && !isAssignee)
            throw new UnauthorizedAccessException("You can only update bookings assigned to you.");

        if (newStatus == BookingStatus.Cancelled)
        {
            if (actorRole != UserRole.Admin)
                throw new UnauthorizedAccessException(EmployeeCannotCancel);
            EnsureCancellable(booking);
            booking.Status = BookingStatus.Cancelled;
            await _unitOfWork.SaveChangesAsync();
            await NotifyCancelledByShopAsync(booking);
        }
        else
        {
            if (!NextStatus.TryGetValue(booking.Status, out var expected) || expected != newStatus)
                throw new InvalidOperationException($"Cannot change a {booking.Status} booking to {newStatus}.");

            // Admins and the assigned employee confirm; only the employee doing the work starts and completes it.
            if (newStatus is BookingStatus.InProgress or BookingStatus.Completed && !isAssignee)
                throw new UnauthorizedAccessException("Only the employee assigned to this job can start it or mark it completed.");
            var now = DateTime.UtcNow;
            if (newStatus == BookingStatus.Confirmed && now >= booking.EndTime)
                throw new InvalidOperationException("This booking's time has passed, so it can no longer be confirmed.");
            if (newStatus == BookingStatus.InProgress && now < booking.StartTime)
                throw new InvalidOperationException(
                    $"This job can't be started before its booked time ({_shop.FormatLocal(booking.StartTime)}).");

            if (newStatus == BookingStatus.Completed)
            {
                // Completing deducts the package's supplies, or a custom service's parts, atomically.
                var lines = booking.Package != null
                    ? booking.Package.PackageItems.Select(pi => (pi.InventoryItemId, Quantity: pi.QuantityRequired, pi.InventoryItem.ItemName))
                    : booking.Items.Select(i => (i.InventoryItemId, i.Quantity, i.InventoryItem.ItemName));

                await _unitOfWork.BeginTransactionAsync();
                try
                {
                    booking.Status = newStatus;
                    booking.CompletedAt = DateTime.UtcNow;

                    foreach (var (itemId, quantity, name) in lines.ToList())
                    {
                        var success = await _unitOfWork.Inventory.DeductStockAsync(itemId, quantity);
                        if (!success)
                            throw new InvalidOperationException($"Insufficient stock for item: {name}");
                    }

                    await _unitOfWork.SaveChangesAsync();
                    await _unitOfWork.CommitTransactionAsync();
                }
                catch
                {
                    await _unitOfWork.RollbackTransactionAsync();
                    throw;
                }

                await _notify.NotifyAsync(booking.CustomerId, "Service completed",
                    $"Your {ServiceName(booking)} is done. Rate your experience with {FullName(booking.Employee)} from My bookings.", "/bookings");
                await NotifyLowStockAsync(lines.Select(l => (l.InventoryItemId, l.Quantity)).ToList());
            }
            else
            {
                booking.Status = newStatus;
                await _unitOfWork.SaveChangesAsync();
                if (newStatus == BookingStatus.Confirmed)
                    await _notify.NotifyAsync(booking.CustomerId, "Booking confirmed",
                        $"Your {ServiceName(booking)} on {When(booking)} is confirmed with {FullName(booking.Employee)}.", "/bookings");
            }
        }

        return await LoadDtoAsync(bookingId);
    }

    public async Task<bool> CancelBookingAsync(int bookingId, int actorUserId, UserRole actorRole)
    {
        var booking = await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId);
        if (booking == null) return false;

        if (actorRole == UserRole.Employee)
            throw new UnauthorizedAccessException(EmployeeCannotCancel);
        if (actorRole == UserRole.Customer && booking.CustomerId != actorUserId)
            throw new UnauthorizedAccessException("You can only cancel your own bookings.");
        if (actorRole != UserRole.Admin && actorRole != UserRole.Customer)
            throw new UnauthorizedAccessException("You can't cancel this booking.");

        EnsureCancellable(booking);
        if (actorRole == UserRole.Customer)
            EnsureCustomerCanChange(booking);
        booking.Status = BookingStatus.Cancelled;
        await _unitOfWork.SaveChangesAsync();

        if (actorRole == UserRole.Customer)
        {
            if (booking.EmployeeId is int employeeId)
                await _notify.NotifyAsync(employeeId, "Booking cancelled",
                    $"{FullName(booking.Customer)} cancelled their {ServiceName(booking)} on {When(booking)}.", "/bookings");
        }
        else
        {
            await NotifyCancelledByShopAsync(booking);
        }
        return true;
    }

    public async Task<IEnumerable<AvailableSlotDto>> GetAvailableSlotsAsync(AvailableSlotsRequestDto request)
    {
        int minutes;
        int? laborMinutes = null;
        if (request.PackageId is int packageId)
        {
            var package = await _unitOfWork.Packages.GetPackageWithItemsAsync(packageId)
                ?? throw new KeyNotFoundException("Package not found.");
            EnsureBookable(package);
            minutes = package.EstimatedDurationMinutes;
        }
        else if (request.DurationMinutes is int duration)
        {
            ValidateLaborMinutes(duration);
            minutes = duration;
            laborMinutes = duration;
        }
        else
        {
            throw new ArgumentException("Choose a service or a duration.");
        }

        return await BuildSlotsAsync(request.Date, minutes, laborMinutes);
    }

    private async Task<List<AvailableSlotDto>> BuildSlotsAsync(DateOnly date, int minutes, int? laborMinutes, int? excludeBookingId = null)
    {
        var length = TimeSpan.FromMinutes(minutes);
        var day = await LoadDayAsync(date);
        if (day.Templates.Count == 0) return new List<AvailableSlotDto>();

        // 30-minute candidates across the union of all employee windows (shop-local wall clock).
        var earliestStart = day.Templates.Min(t => t.WorkStartTime);
        var latestEnd = day.Templates.Max(t => t.WorkEndTime);
        var now = DateTime.UtcNow;

        var slots = new List<AvailableSlotDto>();
        for (var local = earliestStart; local + length <= latestEnd; local += SlotInterval)
        {
            var start = _shop.ToUtc(date, local);
            if (start == null || start <= now) continue;

            var end = start.Value + length;
            var free = FindFreeEmployees(day, start.Value, end, excludeBookingId, laborMinutes);
            if (free.Count > 0)
                slots.Add(new AvailableSlotDto(start.Value, end, free));
        }

        return slots;
    }

    // ── Customer changes ─────────────────────────────────────────────────────

    public async Task<IEnumerable<AvailableSlotDto>> GetRescheduleSlotsAsync(int bookingId, int customerId, DateOnly date)
    {
        var booking = await LoadOwnBookingAsync(bookingId, customerId);
        EnsureCustomerCanChange(booking);
        var minutes = (int)(booking.EndTime - booking.StartTime).TotalMinutes;
        return await BuildSlotsAsync(date, minutes, booking.IsCustom ? minutes : null, booking.Id);
    }

    public async Task<BookingDto> RescheduleBookingAsync(int bookingId, int customerId, RescheduleBookingDto dto)
    {
        var booking = await LoadOwnBookingAsync(bookingId, customerId);
        EnsureCustomerCanChange(booking);

        var notes = CleanNotes(dto.Notes);
        var startTime = FutureStart(dto.StartTime);
        var endTime = startTime + (booking.EndTime - booking.StartTime);
        var employeeId = await AssignEmployeeAsync(startTime, endTime, dto.PreferredEmployeeId, booking.Id);
        var previousEmployeeId = booking.EmployeeId;
        var previousWhen = When(booking);

        // Custom services are priced on the employee's rate; package prices stay as booked.
        if (booking.IsCustom && employeeId != booking.EmployeeId)
        {
            var employee = (await _unitOfWork.Users.GetByIdAsync(employeeId))!;
            booking.LaborCost = ShopSettings.LaborCost(_shop.HourlyRateOf(employee), (int)(endTime - startTime).TotalMinutes);
            booking.Price = booking.LaborCost.Value + (booking.PartsCost ?? 0);
        }

        booking.StartTime = startTime;
        booking.EndTime = endTime;
        booking.EmployeeId = employeeId;
        booking.EmployeeChosenByCustomer = dto.PreferredEmployeeId != null;
        booking.Notes = notes;
        // Confirmed again straight away, or back to Pending for the shop to confirm the new time.
        booking.Status = InitialStatus;

        await _unitOfWork.SaveChangesAsync();

        var customer = FullName(booking.Customer);
        if (previousEmployeeId == employeeId)
        {
            await _notify.NotifyAsync(employeeId, "Booking moved",
                $"{customer} moved their {ServiceName(booking)} from {previousWhen} to {When(booking)}.{ConfirmHint(booking, " Please confirm the new time.")}", "/bookings");
        }
        else
        {
            await _notify.NotifyAsync(employeeId, "New job booked",
                $"{customer} booked a {ServiceName(booking)} on {When(booking)}.{ConfirmHint(booking, " Please confirm it.")}", "/bookings");
            if (previousEmployeeId is int previous)
                await _notify.NotifyAsync(previous, "Job removed from your schedule",
                    $"{customer} rebooked their {ServiceName(booking)} on {previousWhen} with someone else.", "/bookings");
        }
        return await LoadDtoAsync(booking.Id);
    }

    public async Task<int> CancelExpiredPendingBookingsAsync()
    {
        var now = DateTime.UtcNow;
        var expired = (await _unitOfWork.Bookings.GetBookingsByStatusAsync(BookingStatus.Pending))
            .Where(b => b.EndTime < now)
            .ToList();

        foreach (var booking in expired)
            booking.Status = BookingStatus.Cancelled;

        if (expired.Count > 0)
            await _unitOfWork.SaveChangesAsync();
        foreach (var booking in expired)
            await _notify.NotifyAsync(booking.CustomerId, "Booking not confirmed",
                $"Your {ServiceName(booking)} on {When(booking)} couldn't be confirmed in time and has been cancelled. Please choose another time.", "/book");
        return expired.Count;
    }

    // ── Staff changes ────────────────────────────────────────────────────────

    public async Task<ScheduleImpactDto> ResolveConflictsAsync(int employeeId)
    {
        var upcoming = await LoadUpcomingOpenAsync(employeeId);
        var days = new Dictionary<DateOnly, DayContext>();
        var moved = new List<(Booking Booking, string FromName, AvailableEmployeeInfo To)>();
        var needsAttention = 0;

        foreach (var booking in upcoming)
        {
            var day = await DayForAsync(booking.StartTime, days);
            if (IsAssigneeStillFree(day, booking)) continue;

            var free = FindFreeEmployees(day, booking.StartTime, booking.EndTime, booking.Id);
            if (free.Count == 0)
            {
                needsAttention++;
                continue;
            }

            var fromName = FullName(booking.Employee);
            var newId = PickLeastBusy(day, free);
            booking.EmployeeId = newId;
            moved.Add((booking, fromName, free.First(e => e.Id == newId)));
        }

        if (moved.Count > 0)
            await _unitOfWork.SaveChangesAsync();

        foreach (var (booking, fromName, to) in moved)
            await AnnounceReassignmentAsync(booking, fromName, to.Id, to.Name, previousEmployeeId: null);
        if (needsAttention > 0)
            await _notify.NotifyAdminsAsync("Bookings need a new employee",
                $"{needsAttention} upcoming booking{(needsAttention == 1 ? "" : "s")} with {await NameOfAsync(employeeId)} " +
                "can't be moved because nobody else is free. Reassign or cancel them.", "/bookings?filter=attention");

        return new ScheduleImpactDto(moved.Count, needsAttention);
    }

    public async Task<IEnumerable<BookingDto>> GetBookingsNeedingAttentionAsync()
    {
        var upcoming = await LoadUpcomingOpenAsync(null);
        var days = new Dictionary<DateOnly, DayContext>();
        var result = new List<Booking>();

        foreach (var booking in upcoming)
        {
            var day = await DayForAsync(booking.StartTime, days);
            if (!IsAssigneeStillFree(day, booking))
                result.Add(booking);
        }

        return ToDtos(result);
    }

    public async Task<IEnumerable<AvailableEmployeeInfo>> GetReassignOptionsAsync(int bookingId)
    {
        var booking = await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId)
            ?? throw new KeyNotFoundException("Booking not found.");
        EnsureReassignable(booking);

        var day = await LoadDayAsync(_shop.ToShopDate(booking.StartTime));
        return FindFreeEmployees(day, booking.StartTime, booking.EndTime, booking.Id)
            .Where(e => e.Id != booking.EmployeeId)
            .ToList();
    }

    public async Task<BookingDto> ReassignBookingAsync(int bookingId, int employeeId)
    {
        var booking = await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId)
            ?? throw new KeyNotFoundException("Booking not found.");
        EnsureReassignable(booking);

        var day = await LoadDayAsync(_shop.ToShopDate(booking.StartTime));
        if (FindFreeEmployees(day, booking.StartTime, booking.EndTime, booking.Id).All(e => e.Id != employeeId))
            throw new InvalidOperationException("That employee isn't free at this time.");

        // The price stays as booked; only the assignee changes.
        var previousEmployeeId = booking.EmployeeId;
        var fromName = FullName(booking.Employee);
        booking.EmployeeId = employeeId;
        await _unitOfWork.SaveChangesAsync();

        await AnnounceReassignmentAsync(booking, fromName, employeeId, await NameOfAsync(employeeId), previousEmployeeId);
        return await LoadDtoAsync(bookingId);
    }

    // ── Availability helpers ──────────────────────────────────────────────────

    private sealed record DayContext(
        DateOnly Date,
        List<EmployeeScheduleTemplate> Templates,
        HashSet<int> OnLeave,
        List<Booking> Bookings,
        Dictionary<int, (double Average, int Count)> Ratings);

    private async Task<DayContext> LoadDayAsync(DateOnly date)
    {
        var dateKey = DateTimeUtil.AsUtcDate(date);

        var templates = (await _unitOfWork.Schedules.GetActiveTemplatesForDateAsync(dateKey))
            .Where(t => t.CoversDay(date.DayOfWeek)
                     && t.Employee.IsActive
                     && t.Employee.Role == UserRole.Employee)
            .ToList();

        var onLeave = await _unitOfWork.Schedules.GetEmployeeIdsOnLeaveAsync(dateKey);

        // A ±1 day window around the date covers every UTC offset; only overlaps matter below.
        var bookings = (await _unitOfWork.Bookings.GetBookingsByDateRangeAsync(dateKey.AddDays(-1), dateKey.AddDays(2)))
            .Where(b => b.Status != BookingStatus.Cancelled)
            .ToList();

        var ratings = await _unitOfWork.Reviews.GetRatingSummariesAsync(templates.Select(t => t.EmployeeId));

        return new DayContext(date, templates, onLeave, bookings, ratings);
    }

    private async Task<DayContext> DayForAsync(DateTime startUtc, Dictionary<DateOnly, DayContext> cache)
    {
        var date = _shop.ToShopDate(startUtc);
        if (!cache.TryGetValue(date, out var day))
            cache[date] = day = await LoadDayAsync(date);
        return day;
    }

    /// <summary>Open bookings (Pending/Confirmed) that haven't started yet, optionally for one employee.</summary>
    private async Task<List<Booking>> LoadUpcomingOpenAsync(int? employeeId)
    {
        var now = DateTime.UtcNow;
        return (await _unitOfWork.Bookings.GetBookingsByDateRangeAsync(now, now.AddYears(10)))
            .Where(b => (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed)
                     && b.StartTime > now
                     && (employeeId == null || b.EmployeeId == employeeId))
            .OrderBy(b => b.StartTime)
            .ToList();
    }

    private bool IsAssigneeStillFree(DayContext day, Booking booking) =>
        booking.EmployeeId is int id
        && FindFreeEmployees(day, booking.StartTime, booking.EndTime, booking.Id).Any(e => e.Id == id);

    /// <summary>Chosen employee if free; otherwise the least-busy free employee that day.</summary>
    private async Task<int> AssignEmployeeAsync(DateTime startUtc, DateTime endUtc, int? preferredEmployeeId, int? excludeBookingId = null)
    {
        // Same availability rules as the slot finder: schedule template, break, leave, existing bookings.
        var day = await LoadDayAsync(_shop.ToShopDate(startUtc));
        var free = FindFreeEmployees(day, startUtc, endUtc, excludeBookingId);
        if (free.Count == 0)
            throw new InvalidOperationException("This time is no longer available. Please choose another time.");

        if (preferredEmployeeId is int preferredId)
        {
            if (free.All(e => e.Id != preferredId))
                throw new InvalidOperationException("Your chosen technician is no longer available at this time. Please choose another time or technician.");
            return preferredId;
        }

        return PickLeastBusy(day, free);
    }

    /// <summary>Fewest non-cancelled bookings on that shop day, then lowest id.</summary>
    private int PickLeastBusy(DayContext day, List<AvailableEmployeeInfo> free) =>
        free
            .OrderBy(e => day.Bookings.Count(b =>
                b.EmployeeId == e.Id && _shop.ToShopDate(b.StartTime) == day.Date))
            .ThenBy(e => e.Id)
            .First().Id;

    private List<AvailableEmployeeInfo> FindFreeEmployees(
        DayContext day, DateTime startUtc, DateTime endUtc, int? excludeBookingId = null, int? laborMinutes = null)
    {
        var free = new List<AvailableEmployeeInfo>();

        foreach (var templates in day.Templates.GroupBy(t => t.EmployeeId))
        {
            var employeeId = templates.Key;
            if (day.OnLeave.Contains(employeeId)) continue;
            if (!templates.Any(t => TemplateCovers(t, day.Date, startUtc, endUtc))) continue;

            var hasConflict = day.Bookings.Any(b =>
                b.Id != excludeBookingId
                && b.Status != BookingStatus.Cancelled
                && b.EmployeeId == employeeId && b.StartTime < endUtc && b.EndTime > startUtc);
            if (hasConflict) continue;

            var employee = templates.First().Employee;
            var (average, count) = day.Ratings.GetValueOrDefault(employeeId);
            decimal? labor = laborMinutes is int m ? ShopSettings.LaborCost(_shop.HourlyRateOf(employee), m) : null;
            free.Add(new AvailableEmployeeInfo(employeeId, $"{employee.FirstName} {employee.LastName}", average, count, labor));
        }

        return free;
    }

    private bool TemplateCovers(EmployeeScheduleTemplate t, DateOnly date, DateTime startUtc, DateTime endUtc)
    {
        // Work window must cover the entire slot.
        var workStart = _shop.ToUtc(date, t.WorkStartTime);
        var workEnd = _shop.ToUtc(date, t.WorkEndTime);
        if (workStart == null || workEnd == null || startUtc < workStart || endUtc > workEnd)
            return false;

        // Slot must not overlap the break.
        if (t.BreakStartTime is TimeSpan breakStartLocal && t.BreakEndTime is TimeSpan breakEndLocal)
        {
            var breakStart = _shop.ToUtc(date, breakStartLocal);
            var breakEnd = _shop.ToUtc(date, breakEndLocal);
            if (breakStart != null && breakEnd != null && startUtc < breakEnd && endUtc > breakStart)
                return false;
        }

        return true;
    }

    // ── Notifications ────────────────────────────────────────────────────────

    private const string EmployeeCannotCancel =
        "Employees can't cancel bookings. If you can't take this job, request leave or ask your manager to reassign it.";

    /// <summary>Status for a new or changed booking: Confirmed when auto-confirm is on, otherwise Pending.</summary>
    private BookingStatus InitialStatus => _shop.AutoConfirmBookings ? BookingStatus.Confirmed : BookingStatus.Pending;

    /// <summary>Asks staff to confirm only when the booking is still waiting for it.</summary>
    private static string ConfirmHint(Booking b, string text) => b.Status == BookingStatus.Pending ? text : "";

    private static string ServiceName(Booking b) => b.Package?.Name ?? "custom service";
    private static string FullName(User? u) => u == null ? "the shop" : $"{u.FirstName} {u.LastName}";
    private string When(Booking b) => _shop.FormatLocal(b.StartTime);

    private async Task<string> NameOfAsync(int userId) => FullName(await _unitOfWork.Users.GetByIdAsync(userId));

    private async Task<BookingDto> AnnounceNewBookingAsync(int bookingId)
    {
        var booking = (await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId))!;
        if (booking.EmployeeId is int employeeId)
            await _notify.NotifyAsync(employeeId, "New job booked",
                $"{FullName(booking.Customer)} booked a {ServiceName(booking)} on {When(booking)}.{ConfirmHint(booking, " Please confirm it.")}", "/bookings");
        return ToDto(booking);
    }

    private async Task NotifyCancelledByShopAsync(Booking booking)
    {
        await _notify.NotifyAsync(booking.CustomerId, "Booking cancelled",
            $"Your {ServiceName(booking)} on {When(booking)} has been cancelled by the shop. You're welcome to book another time.", "/book");
        if (booking.EmployeeId is int employeeId)
            await _notify.NotifyAsync(employeeId, "Job cancelled",
                $"{FullName(booking.Customer)}'s {ServiceName(booking)} on {When(booking)} has been cancelled.", "/bookings");
    }

    /// <summary>Tells the new employee, the previous one (when an admin moved it), and the customer if they had chosen the employee.</summary>
    private async Task AnnounceReassignmentAsync(Booking booking, string fromName, int toId, string toName, int? previousEmployeeId)
    {
        await _notify.NotifyAsync(toId, "New job assigned",
            $"{FullName(booking.Customer)}'s {ServiceName(booking)} on {When(booking)} is now assigned to you.", "/bookings");
        if (previousEmployeeId is int previous && previous != toId)
            await _notify.NotifyAsync(previous, "Job reassigned",
                $"{FullName(booking.Customer)}'s {ServiceName(booking)} on {When(booking)} has been given to {toName}.", "/bookings");
        if (booking.EmployeeChosenByCustomer)
        {
            var canChange = DateTime.UtcNow < _shop.CustomerChangeDeadline(booking.StartTime, booking.CreatedAt);
            await _notify.NotifyAsync(booking.CustomerId, "Your booking has changed",
                $"{fromName} is no longer available for your {ServiceName(booking)} on {When(booking)}. {toName} will look after you instead. " +
                (canChange ? "If you'd prefer another time, you can change the booking from My bookings."
                           : "If this doesn't suit you, please contact us."), "/bookings");
        }
    }

    /// <summary>Warns admins about items that just dropped to or below their minimum level.</summary>
    private async Task NotifyLowStockAsync(List<(int ItemId, int Quantity)> deducted)
    {
        foreach (var (itemId, quantity) in deducted)
        {
            var item = await _unitOfWork.Inventory.GetByIdAsync(itemId);
            if (item == null) continue;
            var wasAbove = item.CurrentStock + quantity > item.MinimumThreshold;
            if (wasAbove && item.CurrentStock <= item.MinimumThreshold)
                await _notify.NotifyAdminsAsync(item.CurrentStock == 0 ? $"{item.ItemName} is out of stock" : $"{item.ItemName} is running low",
                    $"{item.CurrentStock} {item.Unit} left (minimum {item.MinimumThreshold}). Services that use it may become unavailable.", "/inventory");
        }
    }

    // ── Validation helpers ───────────────────────────────────────────────────

    private async Task<BookingDto> LoadDtoAsync(int bookingId) =>
        ToDto(await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId)
            ?? throw new InvalidOperationException("Failed to load the booking."));

    private BookingDto ToDto(Booking booking)
    {
        var dto = _mapper.Map<BookingDto>(booking);
        var open = booking.Status is BookingStatus.Pending or BookingStatus.Confirmed;
        return open ? dto with { ChangeableUntil = _shop.CustomerChangeDeadline(booking.StartTime, booking.CreatedAt) } : dto;
    }

    private List<BookingDto> ToDtos(IEnumerable<Booking> bookings) => bookings.Select(ToDto).ToList();

    /// <summary>Customers change or cancel only open bookings, and only until the change deadline.</summary>
    private void EnsureCustomerCanChange(Booking booking)
    {
        if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Confirmed)
            throw new InvalidOperationException("Only Pending or Confirmed bookings can be changed.");
        if (DateTime.UtcNow >= _shop.CustomerChangeDeadline(booking.StartTime, booking.CreatedAt))
            throw new InvalidOperationException(
                $"Bookings can be changed or cancelled up to {_shop.CustomerChangeCutoff.TotalHours:0.#} hours before the appointment. Please contact the shop.");
    }

    private async Task<Booking> LoadOwnBookingAsync(int bookingId, int customerId)
    {
        var booking = await _unitOfWork.Bookings.GetBookingWithDetailsAsync(bookingId)
            ?? throw new KeyNotFoundException("Booking not found.");
        if (booking.CustomerId != customerId)
            throw new UnauthorizedAccessException("You can only change your own bookings.");
        return booking;
    }

    private static string? CleanNotes(string? notes)
    {
        var cleaned = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (cleaned?.Length > 500)
            throw new ArgumentException("Notes must be at most 500 characters.");
        return cleaned;
    }

    private static DateTime FutureStart(DateTime start)
    {
        var utc = DateTimeUtil.AsUtcInstant(start);
        if (utc <= DateTime.UtcNow)
            throw new InvalidOperationException("Bookings must be for a future time.");
        return utc;
    }

    private static void ValidateLaborMinutes(int minutes)
    {
        if (minutes < MinCustomMinutes || minutes > MaxCustomMinutes || minutes % 30 != 0)
            throw new ArgumentException(
                $"Labor time must be between {MinCustomMinutes / 60.0:0.#} and {MaxCustomMinutes / 60} hours, in half-hour steps.");
    }

    private sealed record PartLine(InventoryItem Item, int Quantity);

    /// <summary>Checks each requested part: offered (has a price), in stock, listed once, sensible quantity.</summary>
    private async Task<List<PartLine>> ResolvePartsAsync(List<CustomPartDto>? requested)
    {
        if (requested == null || requested.Count == 0) return new List<PartLine>();
        if (requested.Count > MaxCustomParts)
            throw new ArgumentException($"A custom service can include at most {MaxCustomParts} parts.");
        if (requested.Select(p => p.InventoryItemId).Distinct().Count() != requested.Count)
            throw new ArgumentException("Each part can be added only once.");

        var lines = new List<PartLine>();
        foreach (var part in requested)
        {
            if (part.Quantity < 1 || part.Quantity > MaxPartQuantity)
                throw new ArgumentException($"Part quantities must be between 1 and {MaxPartQuantity}.");

            var item = await _unitOfWork.Inventory.GetByIdAsync(part.InventoryItemId)
                ?? throw new KeyNotFoundException("Part not found.");
            if (item.UnitPrice <= 0)
                throw new InvalidOperationException($"{item.ItemName} can't be added to a custom service.");
            if (item.CurrentStock < part.Quantity)
                throw new InvalidOperationException(
                    $"Only {item.CurrentStock} {item.Unit} of {item.ItemName} available. Please lower the quantity.");

            lines.Add(new PartLine(item, part.Quantity));
        }
        return lines;
    }

    private static BookingItemDto ToItemDto(PartLine p) =>
        new(p.Item.Id, p.Item.ItemName, p.Item.Unit, p.Quantity, p.Item.UnitPrice);

    /// <summary>A package can be booked when it is active and current stock covers one service.</summary>
    private static void EnsureBookable(Package package)
    {
        if (!package.IsActive)
            throw new InvalidOperationException("This service is no longer offered.");
        if (!PackageStock.IsInStock(package))
            throw new InvalidOperationException(
                "This service is temporarily unavailable. Please choose another service or try again later.");
    }

    private static void EnsureCancellable(Booking booking)
    {
        if (booking.Status == BookingStatus.Completed || booking.Status == BookingStatus.Cancelled)
            throw new InvalidOperationException("Cannot cancel a completed or already cancelled booking.");
    }

    private static void EnsureReassignable(Booking booking)
    {
        if (booking.Status != BookingStatus.Pending && booking.Status != BookingStatus.Confirmed)
            throw new InvalidOperationException("Only Pending or Confirmed bookings can be reassigned.");
    }
}
