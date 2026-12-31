using AutoShine.Models.Entities;
using AutoShine.Models.Enums;

namespace AutoShine.Repository.Interfaces;

public interface IScheduleRepository
{
    // Templates
    Task<IEnumerable<EmployeeScheduleTemplate>> GetTemplatesByEmployeeAsync(int employeeId);
    Task<IEnumerable<EmployeeScheduleTemplate>> GetActiveTemplatesForDateAsync(DateTime date);
    Task<EmployeeScheduleTemplate?> GetTemplateByIdAsync(int id);
    Task AddTemplateAsync(EmployeeScheduleTemplate template);
    void UpdateTemplate(EmployeeScheduleTemplate template);
    void RemoveTemplate(EmployeeScheduleTemplate template);

    // Leaves
    Task<IEnumerable<EmployeeLeave>> GetLeavesByEmployeeAsync(int employeeId);
    /// <summary>True when the employee has Approved leave covering the date.</summary>
    Task<bool> IsOnLeaveAsync(int employeeId, DateTime date);
    /// <summary>Employees with Approved leave covering the date.</summary>
    Task<HashSet<int>> GetEmployeeIdsOnLeaveAsync(DateTime date);
    /// <summary>True when a Pending or Approved leave of the employee overlaps [start, end] (dates inclusive).</summary>
    Task<bool> HasOverlappingLeaveAsync(int employeeId, DateTime start, DateTime end, int? excludeLeaveId = null);
    Task AddLeaveAsync(EmployeeLeave leave);
    void RemoveLeave(EmployeeLeave leave);
    Task<EmployeeLeave?> GetLeaveByIdAsync(int id);
    Task<IEnumerable<EmployeeLeave>> GetAllLeavesAsync(LeaveStatus? status = null);
    Task<int> CountLeavesAsync(LeaveStatus status);
}
