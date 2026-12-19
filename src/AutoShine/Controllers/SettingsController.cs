using AutoShine.Common;
using AutoShine.Service.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AutoShine.Controllers;

/// <summary>Shop settings the app needs to adapt its screens.</summary>
[ApiController]
[Route("api/[controller]")]
[Authorize]
public class SettingsController : ControllerBase
{
    private readonly ShopSettings _shop;
    public SettingsController(ShopSettings shop) => _shop = shop;

    [HttpGet]
    public ActionResult<ApiResponse<ShopSettingsDto>> Get()
        => Ok(ApiResponse<ShopSettingsDto>.Ok(new ShopSettingsDto(
            _shop.AutoConfirmBookings, _shop.CustomerChangeCutoff.TotalHours)));
}

/// <param name="AutoConfirmBookings">Bookings are Confirmed when made; no manual confirmation step.</param>
/// <param name="CustomerChangeCutoffHours">How long before an appointment customers can still change or cancel it.</param>
public record ShopSettingsDto(bool AutoConfirmBookings, double CustomerChangeCutoffHours);
