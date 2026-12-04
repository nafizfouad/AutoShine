using AutoShine.Service.DTOs.Dashboard;

namespace AutoShine.Service.Interfaces;

public interface IDashboardService
{
    Task<AdminDashboardDto> GetAdminSummaryAsync();
}
