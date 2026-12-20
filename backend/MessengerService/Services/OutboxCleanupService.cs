using Microsoft.EntityFrameworkCore;
using MessengerService.Data;

namespace MessengerService.Services;

public sealed class OutboxCleanupService : BackgroundService
{
    private const int DefaultBatchSize = 5_000;
    private const int DefaultRetentionDays = 30;
    private const int DefaultIntervalMinutes = 60;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<OutboxCleanupService> _logger;

    public OutboxCleanupService(
        IServiceScopeFactory scopeFactory,
        IConfiguration configuration,
        ILogger<OutboxCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _configuration = configuration;
        _logger = logger;
    }

    public static async Task<int> DeleteExpiredAsync(
        MessengerDbContext db,
        DateTime cutoffUtc,
        int batchSize,
        CancellationToken cancellationToken)
    {
        if (batchSize <= 0)
            throw new ArgumentOutOfRangeException(nameof(batchSize));

        var totalDeleted = 0;
        while (!cancellationToken.IsCancellationRequested)
        {
            var ids = await db.OutboxMessages
                .AsNoTracking()
                .Where(message =>
                    !message.IsDeadLetter &&
                    message.ProcessedAt != null &&
                    message.ProcessedAt < cutoffUtc)
                .OrderBy(message => message.ProcessedAt)
                .ThenBy(message => message.Id)
                .Select(message => message.Id)
                .Take(batchSize)
                .ToArrayAsync(cancellationToken);

            if (ids.Length == 0)
                break;

            var deleted = await db.OutboxMessages
                .Where(message => ids.Contains(message.Id))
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
            _configuration.GetValue("Retention:OutboxCleanupIntervalMinutes", DefaultIntervalMinutes)));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = await CleanupOnceAsync(stoppingToken);
                if (deleted > 0)
                    _logger.LogInformation("Removed {Count} expired outbox events.", deleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to clean expired outbox events.");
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
            _configuration.GetValue("Retention:OutboxDays", DefaultRetentionDays));
        var batchSize = Math.Max(
            1,
            _configuration.GetValue("Retention:CleanupBatchSize", DefaultBatchSize));
        var cutoffUtc = DateTime.UtcNow.AddDays(-retentionDays);

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessengerDbContext>();
        return await DeleteExpiredAsync(db, cutoffUtc, batchSize, cancellationToken);
    }
}
