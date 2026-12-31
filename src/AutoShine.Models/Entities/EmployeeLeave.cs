using AutoShine.Models.Common;
using AutoShine.Models.Enums;

namespace AutoShine.Models.Entities;

/// <summary>
/// A period (one or more whole days) in which an employee is away. Employees request leave
/// (Pending) and an Admin approves or rejects it; leave the Admin records directly is Approved.
/// Only Approved leave removes the employee from availability.
/// </summary>
public class EmployeeLeave : BaseEntity
{
    public int EmployeeId { get; set; }
    public DateTime StartDate { get; set; }     // date-only, inclusive
    public DateTime EndDate { get; set; }       // date-only, inclusive
    public string? Reason { get; set; }

    public LeaveStatus Status { get; set; } = LeaveStatus.Approved;
    /// <summary>Admin's note when approving or rejecting a request.</summary>
    public string? ReviewNote { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public virtual User Employee { get; set; } = null!;

    public bool Covers(DateTime date) => StartDate <= date && EndDate >= date;
}
