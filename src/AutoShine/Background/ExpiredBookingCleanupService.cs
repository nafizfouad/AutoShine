using AutoShine.Service.Interfaces;

namespace AutoShine.Background;

/// <summary>
/// Periodically cancels bookings that were never confirmed before their appointment ended,
/// so stale requests don't linger as Pending. Disable with Bookings:AutoCancelExpiredPending=false.
/// </summary>
public class ExpiredBookingCleanupService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<ExpiredBookingCleanupService> _logger;

    public ExpiredBookingCleanupService(IServiceScopeFactory scopeFactory, ILogger<ExpiredBookingCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var bookings = scope.ServiceProvider.GetRequiredService<IBookingService>();
                var cancelled = await bookings.CancelExpiredPendingBookingsAsync();
                if (cancelled > 0)
                    _logger.LogInformation("Cancelled {Count} unconfirmed booking(s) whose time had passed.", cancelled);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                _logger.LogError(ex, "Expired booking cleanup failed.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
