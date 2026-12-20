using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using MessengerService.Data;
using StorageService.Services;

namespace MessengerService.Services;

public sealed class MessageStorageReferenceLookup(MessengerDbContext db)
{
    public async Task<IReadOnlySet<string>> FindReferencedPathsAsync(
        IReadOnlyList<string> paths,
        CancellationToken cancellationToken)
    {
        var normalized = paths
            .Select(path => path.Trim().TrimStart('/').Replace('\\', '/'))
            .Select(path => path.StartsWith("uploads/", StringComparison.OrdinalIgnoreCase)
                ? path["uploads/".Length..]
                : path)
            .Where(path => path.StartsWith("messages/", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (normalized.Length == 0)
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        return (await db.MessageAttachments
                .AsNoTracking()
                .Where(attachment => normalized.Contains(attachment.RelativePath))
                .Select(attachment => attachment.RelativePath)
                .ToListAsync(cancellationToken))
            .Select(path => path.Replace('\\', '/'))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}

public sealed class MessageStorageReconciliationService(
    IServiceScopeFactory scopeFactory,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuration,
    ILogger<MessageStorageReconciliationService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(
            5,
            configuration.GetValue("Retention:PersistentStorageCleanupIntervalMinutes", 60)));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = await CleanupOnceAsync(stoppingToken);
                if (deleted > 0)
                    logger.LogInformation("Removed {Count} orphan message files from persistent Storage.", deleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Persistent message Storage reconciliation failed.");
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

    public async Task<int> CleanupOnceAsync(CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddHours(-Math.Max(
            1,
            configuration.GetValue("Retention:PersistentStorageOrphanGraceHours", 24)));
        var maxEntries = Math.Max(
            1,
            configuration.GetValue("Retention:PersistentStorageCleanupMaxEntriesPerRun", 10_000));
        var maxFiles = Math.Max(
            1,
            configuration.GetValue("Retention:PersistentStorageCleanupMaxFilesPerRun", 1_000));
        var batchSize = Math.Max(
            1,
            configuration.GetValue("Retention:PersistentStorageCleanupBatchSize", 100));
        var client = httpClientFactory.CreateClient("StorageService");
        var scanLimit = Math.Min(50_000, checked(maxEntries * 4));
        using var inventoryResponse = await client.GetAsync(
            $"/api/storage/inventory?folder=uploads&olderThanUtc={Uri.EscapeDataString(cutoff.ToString("O"))}&maxEntries={maxEntries}&maxScanEntries={scanLimit}",
            cancellationToken);
        inventoryResponse.EnsureSuccessStatusCode();
        var inventory = await inventoryResponse.Content.ReadFromJsonAsync<List<StorageInventoryItem>>(
            cancellationToken: cancellationToken) ?? [];

        using var scope = scopeFactory.CreateScope();
        var lookup = scope.ServiceProvider.GetRequiredService<MessageStorageReferenceLookup>();
        var deleted = 0;
        foreach (var batch in inventory.Chunk(batchSize))
        {
            var paths = batch.Select(item => item.Path).ToArray();
            var referenced = await lookup.FindReferencedPathsAsync(paths, cancellationToken);
            foreach (var path in paths)
            {
                if (deleted >= maxFiles)
                    return deleted;
                var relative = path.TrimStart('/').Replace("uploads/", string.Empty);
                if (referenced.Contains(relative))
                    continue;

                using var request = new HttpRequestMessage(
                    HttpMethod.Delete,
                    $"/api/storage/delete?path={Uri.EscapeDataString(path)}");
                request.Headers.Add("X-Storage-Owner-Id", "messenger-service");
                using var response = await client.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode || response.StatusCode == System.Net.HttpStatusCode.NotFound)
                    deleted++;
            }
        }

        return deleted;
    }
}
