using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

namespace TInterestAPI.Services;

public class ProfileViewCleanupService : BackgroundService
{
    private readonly IServiceProvider _provider;
    private readonly ILogger<ProfileViewCleanupService> _logger;

    public ProfileViewCleanupService(
        IServiceProvider provider,
        ILogger<ProfileViewCleanupService> logger)
    {
        _provider = provider;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deletedCount = await DeleteExpiredViewsAsync(stoppingToken);
                if (deletedCount > 0)
                    _logger.LogInformation("Removed {Count} expired profile views", deletedCount);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to clean expired profile views");
            }

            try
            {
                await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    private async Task<int> DeleteExpiredViewsAsync(CancellationToken cancellationToken)
    {
        const int batchSize = 5_000;
        var cutoff = DateTime.UtcNow.AddDays(-30);
        var totalDeleted = 0;

        while (!cancellationToken.IsCancellationRequested)
        {
            using var scope = _provider.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

            var expiredIds = await db.ProfileViews
                .AsNoTracking()
                .Where(view => view.ViewedAt < cutoff)
                .OrderBy(view => view.ViewedAt)
                .ThenBy(view => view.Id)
                .Select(view => view.Id)
                .Take(batchSize)
                .ToArrayAsync(cancellationToken);

            if (expiredIds.Length == 0)
                break;

            var deleted = await db.ProfileViews
                .Where(view => expiredIds.Contains(view.Id))
                .ExecuteDeleteAsync(cancellationToken);

            totalDeleted += deleted;
            if (deleted == 0)
                break;
        }

        return totalDeleted;
    }
}
