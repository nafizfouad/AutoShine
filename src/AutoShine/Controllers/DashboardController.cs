using AutoShine.Common;
using AutoShine.Service.DTOs.Dashboard;
using AutoShine.Service.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoShine.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize(Roles = "Admin")]
public class DashboardController : ControllerBase
{
    private readonly IDashboardService _dashboardService;

    public DashboardController(IDashboardService dashboardService)
    {
        _dashboardService = dashboardService;
    }

    /// <summary>Admin dashboard figures: users, bookings today/pending, this month's revenue, recent bookings, low stock.</summary>
    [HttpGet("admin")]
    public async Task<ActionResult<ApiResponse<AdminDashboardDto>>> GetAdminSummary()
        => Ok(ApiResponse<AdminDashboardDto>.Ok(await _dashboardService.GetAdminSummaryAsync()));
}
