using AutoShine.Models.Common;
using AutoShine.Models.Enums;

namespace AutoShine.Models.Entities;

/// <summary>
/// A booked appointment, either for a catalogue <see cref="Package"/> or for a custom service
/// (PackageId is null) whose work description, parts and labor live on the booking itself.
/// </summary>
public class Booking : BaseEntity
{
    public int CustomerId { get; set; }
    public User Customer { get; set; } = null!;

    public int? EmployeeId { get; set; }
    public User? Employee { get; set; }
    /// <summary>True when the customer picked this employee themselves (not "no preference").</summary>
    public bool EmployeeChosenByCustomer { get; set; }

    public int? PackageId { get; set; }
    public Package? Package { get; set; }

    /// <summary>Total price at the time of booking, so later price changes don't rewrite history.</summary>
    public decimal Price { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime EndTime { get; set; }
    public BookingStatus Status { get; set; } = BookingStatus.Pending;
    /// <summary>When the job was marked Completed; revenue is counted by this date.</summary>
    public DateTime? CompletedAt { get; set; }
    public string? Notes { get; set; }

    // Custom service only
    public string? CustomDescription { get; set; }
    public decimal? LaborCost { get; set; }
    public decimal? PartsCost { get; set; }
    public ICollection<BookingItem> Items { get; set; } = new List<BookingItem>();

    public bool IsCustom => PackageId == null;

    // Navigation
    public Review? Review { get; set; }
}
