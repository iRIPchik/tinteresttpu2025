using Microsoft.EntityFrameworkCore;
using NotificationService.Data;

namespace NotificationService.Services;

public sealed class NotificationCleanupService : BackgroundService
{
    private const int DefaultBatchSize = 5_000;
    private const int DefaultRetentionDays = 90;
    private const int DefaultIntervalMinutes = 60;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NotificationCleanupService> _logger;

    public NotificationCleanupService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<NotificationCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public static async Task<int> DeleteExpiredAsync(
        NotificationDbContext db,
        DateTime cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (batchSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(batchSize));

        var totalDeleted = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var ids = await db.Notifications
                .AsNoTracking()
                .Where(notification => notification.CreatedAt < cutoffUtc)
                .OrderBy(notification => notification.CreatedAt)
                .ThenBy(notification => notification.Id)
                .Select(notification => notification.Id)
                .Take(batchSize)
                .ToArrayAsync(cancellationToken);

            if (ids.Length == 0)
                break;

            var deleted = await db.Notifications
                .Where(notification => ids.Contains(notification.Id))
                .ExecuteDeleteAsync(cancellationToken);

            totalDeleted += deleted;
            if (deleted == 0)
                break;
        }

        return totalDeleted;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(
            1,
            _configuration.GetValue("Retention:NotificationCleanupIntervalMinutes", DefaultIntervalMinutes)));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = await CleanupOnceAsync(stoppingToken);
                if (deleted > 0)
                    _logger.LogInformation("Removed {Count} expired notifications.", deleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to clean expired notifications.");
            }

            try
            {
                await Task.Delay(interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task<int> CleanupOnceAsync(CancellationToken cancellationToken)
    {
        var retentionDays = Math.Max(
            1,
            _configuration.GetValue("Retention:NotificationDays", DefaultRetentionDays));
        var batchSize = Math.Max(
            1,
            _configuration.GetValue("Retention:CleanupBatchSize", DefaultBatchSize));
        var cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<NotificationDbContext>();
        return await DeleteExpiredAsync(db, cutoffUtc, batchSize, cancellationToken);
    }
}
