using AutoShine.Common;
using AutoShine.Models.Enums;
using AutoShine.Service.DTOs.Bookings;
using AutoShine.Service.DTOs.Common;
using AutoShine.Service.DTOs.Inventory;
using AutoShine.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoShine.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class BookingsController : ControllerBase
{
    private readonly IBookingService _bookingService;

    public BookingsController(IBookingService bookingService)
    {
        _bookingService = bookingService;
    }

    private int GetCurrentUserId() => User.GetUserId();

    private UserRole GetCurrentUserRole() => User.GetUserRole();

    private bool CanView(BookingDto booking) => GetCurrentUserRole() switch
    {
        UserRole.Admin => true,
        UserRole.Employee => booking.EmployeeId == GetCurrentUserId(),
        _ => booking.CustomerId == GetCurrentUserId()
    };

    /// <summary>Get all bookings with optional status filter (Admin only).</summary>
    [HttpGet]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<PagedResult<BookingDto>>>> GetAllBookings(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] BookingStatus? status = null)
    {
        var result = await _bookingService.GetAllBookingsAsync(page, pageSize, status);
        return Ok(ApiResponse<PagedResult<BookingDto>>.Ok(result));
    }

    /// <summary>Get my bookings (Customer) or assigned bookings (Employee).</summary>
    [HttpGet("my")]
    public async Task<ActionResult<ApiResponse<IEnumerable<BookingDto>>>> GetMyBookings()
    {
        var userId = GetCurrentUserId();
        var role = GetCurrentUserRole();

        IEnumerable<BookingDto> bookings = role switch
        {
            UserRole.Employee => await _bookingService.GetEmployeeBookingsAsync(userId),
            _ => await _bookingService.GetCustomerBookingsAsync(userId)
        };

        return Ok(ApiResponse<IEnumerable<BookingDto>>.Ok(bookings));
    }

    /// <summary>Get a specific booking by ID.</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> GetBooking(int id)
    {
        var booking = await _bookingService.GetBookingByIdAsync(id);
        if (booking == null) return NotFound(ApiResponse<BookingDto>.Fail("Booking not found."));
        if (!CanView(booking))
            return StatusCode(StatusCodes.Status403Forbidden, ApiResponse<BookingDto>.Fail("You do not have access to this booking."));
        return Ok(ApiResponse<BookingDto>.Ok(booking));
    }

    /// <summary>
    /// Available time slots on a date (yyyy-MM-dd, shop time zone) for a package, or for a custom
    /// service of the given duration (each employee then carries their labor cost).
    /// </summary>
    [HttpGet("available-slots")]
    public async Task<ActionResult<ApiResponse<IEnumerable<AvailableSlotDto>>>> GetAvailableSlots(
        [FromQuery] int? packageId,
        [FromQuery] DateOnly date,
        [FromQuery] int? durationMinutes = null)
    {
        var slots = await _bookingService.GetAvailableSlotsAsync(new AvailableSlotsRequestDto(packageId, date, durationMinutes));
        return Ok(ApiResponse<IEnumerable<AvailableSlotDto>>.Ok(slots));
    }

    // ── Custom services ─────────────────────────────────────────────────────

    /// <summary>Parts a customer can add to a custom service (priced and in stock).</summary>
    [HttpGet("custom/parts")]
    public async Task<ActionResult<ApiResponse<IEnumerable<CustomPartOptionDto>>>> GetCustomParts()
        => Ok(ApiResponse<IEnumerable<CustomPartOptionDto>>.Ok(await _bookingService.GetCustomPartsAsync()));

    /// <summary>Price estimate for a custom service: parts plus labor across employee rates.</summary>
    [HttpPost("custom/quote")]
    public async Task<ActionResult<ApiResponse<CustomQuoteDto>>> QuoteCustom([FromBody] CustomQuoteRequestDto dto)
        => Ok(ApiResponse<CustomQuoteDto>.Ok(await _bookingService.QuoteCustomServiceAsync(dto)));

    /// <summary>Book a custom service for the signed-in customer.</summary>
    [HttpPost("custom")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> CreateCustom([FromBody] CreateCustomBookingDto dto)
    {
        var booking = await _bookingService.CreateCustomBookingAsync(GetCurrentUserId(), dto);
        return CreatedAtAction(nameof(GetBooking), new { id = booking.Id },
            ApiResponse<BookingDto>.Ok(booking, "Booking created."));
    }

    // ── Customer changes ────────────────────────────────────────────────────

    /// <summary>Times the customer can move their booking to on a date (yyyy-MM-dd, shop time zone).</summary>
    [HttpGet("{id:int}/reschedule-slots")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<ApiResponse<IEnumerable<AvailableSlotDto>>>> GetRescheduleSlots(int id, [FromQuery] DateOnly date)
        => Ok(ApiResponse<IEnumerable<AvailableSlotDto>>.Ok(await _bookingService.GetRescheduleSlotsAsync(id, GetCurrentUserId(), date)));

    /// <summary>Move the customer's booking to another time; allowed until the change deadline.</summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> Reschedule(int id, [FromBody] RescheduleBookingDto dto)
    {
        var booking = await _bookingService.RescheduleBookingAsync(id, GetCurrentUserId(), dto);
        return Ok(ApiResponse<BookingDto>.Ok(booking, "Booking changed."));
    }

    // ── Staff changes (Admin) ───────────────────────────────────────────────

    /// <summary>Upcoming bookings whose employee is no longer available (leave, schedule change, deactivation).</summary>
    [HttpGet("needs-attention")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<IEnumerable<BookingDto>>>> GetNeedingAttention()
        => Ok(ApiResponse<IEnumerable<BookingDto>>.Ok(await _bookingService.GetBookingsNeedingAttentionAsync()));

    /// <summary>Other employees free for the booking's time.</summary>
    [HttpGet("{id:int}/reassign-options")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<IEnumerable<AvailableEmployeeInfo>>>> GetReassignOptions(int id)
        => Ok(ApiResponse<IEnumerable<AvailableEmployeeInfo>>.Ok(await _bookingService.GetReassignOptionsAsync(id)));

    [HttpPatch("{id:int}/employee")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> Reassign(int id, [FromBody] ReassignBookingDto dto)
    {
        var booking = await _bookingService.ReassignBookingAsync(id, dto.EmployeeId);
        return Ok(ApiResponse<BookingDto>.Ok(booking, "Booking reassigned."));
    }

    /// <summary>Create a new booking (Customer).</summary>
    [HttpPost]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> CreateBooking([FromBody] CreateBookingDto dto)
    {
        var customerId = GetCurrentUserId();
        var booking = await _bookingService.CreateBookingAsync(customerId, dto);
        return CreatedAtAction(nameof(GetBooking), new { id = booking.Id },
            ApiResponse<BookingDto>.Ok(booking, "Booking created."));
    }

    /// <summary>Update a booking's status (Employee or Admin).</summary>
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Employee,Admin")]
    public async Task<ActionResult<ApiResponse<BookingDto>>> UpdateStatus(int id, [FromBody] UpdateBookingStatusDto dto)
    {
        var actorId = GetCurrentUserId();
        var booking = await _bookingService.UpdateBookingStatusAsync(id, dto.Status, actorId, GetCurrentUserRole());
        if (booking == null) return NotFound(ApiResponse<BookingDto>.Fail("Booking not found."));
        return Ok(ApiResponse<BookingDto>.Ok(booking, "Status updated."));
    }

    /// <summary>Cancel a booking.</summary>
    [HttpDelete("{id:int}")]
    public async Task<ActionResult<ApiResponse<bool>>> CancelBooking(int id)
    {
        var actorId = GetCurrentUserId();
        var success = await _bookingService.CancelBookingAsync(id, actorId, GetCurrentUserRole());
        if (!success) return NotFound(ApiResponse<bool>.Fail("Booking not found."));
        return Ok(ApiResponse<bool>.Ok(true, "Booking cancelled."));
    }
}
