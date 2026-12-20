using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;

namespace MessengerService.Services;

public class TempUploadsCleanupService : BackgroundService
{
    private const int DefaultMaxFilesPerRun = 1_000;
    private const int DefaultMaxEntriesPerRun = 10_000;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<TempUploadsCleanupService> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _maxAge;
    private readonly int _maxFilesPerRun;
    private readonly int _maxEntriesPerRun;

    public TempUploadsCleanupService(
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<TempUploadsCleanupService> logger)
    {
        _environment = environment;
        _logger = logger;
        _interval = GetCleanupInterval(configuration);
        _maxAge = GetMaxAge(configuration);
        _maxFilesPerRun = GetPositiveInt(
            configuration,
            "Retention:TempUploadsMaxFilesPerRun",
            "TEMP_UPLOADS_MAX_FILES_PER_RUN",
            DefaultMaxFilesPerRun);
        _maxEntriesPerRun = GetPositiveInt(
            configuration,
            "Retention:TempUploadsMaxEntriesPerRun",
            "TEMP_UPLOADS_MAX_ENTRIES_PER_RUN",
            DefaultMaxEntriesPerRun);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = CleanupTempUploads(stoppingToken);
                if (deleted > 0)
                    _logger.LogInformation("Removed {Count} expired temporary upload files.", deleted);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to clean temp uploads directory.");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (TaskCanceledException)
            {
                break;
            }
        }
    }

    public static int DeleteExpiredFiles(
        string tempUploadsRoot,
        DateTime cutoffUtc,
        int maxFiles,
        int maxEntries = DefaultMaxEntriesPerRun,
        CancellationToken cancellationToken = default)
    {
        if (maxFiles <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFiles));
        if (maxEntries <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxEntries));

        Directory.CreateDirectory(tempUploadsRoot);
        var root = Path.GetFullPath(tempUploadsRoot);
        var deleted = 0;
        var scanned = 0;
        var directoriesToCheck = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pendingDirectories = new Stack<string>();
        pendingDirectories.Push(root);

        while (pendingDirectories.Count > 0 && scanned < maxEntries && deleted < maxFiles)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var directory = pendingDirectories.Pop();
            IEnumerable<string> entries;
            try
            {
                entries = Directory.EnumerateFileSystemEntries(directory);
            }
            catch (IOException)
            {
                continue;
            }
            catch (UnauthorizedAccessException)
            {
                continue;
            }

            foreach (var entry in entries)
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (++scanned > maxEntries || deleted >= maxFiles)
                    break;

                try
                {
                    var attributes = File.GetAttributes(entry);
                    if ((attributes & FileAttributes.ReparsePoint) != 0)
                        continue;

                    if ((attributes & FileAttributes.Directory) != 0)
                    {
                        pendingDirectories.Push(entry);
                        continue;
                    }

                    if (File.GetLastWriteTimeUtc(entry) >= cutoffUtc)
                        continue;

                    File.Delete(entry);
                    deleted++;
                    directoriesToCheck.Add(Path.GetDirectoryName(entry)!);
                }
                catch (IOException)
                {
                    // Best-effort cleanup.
                }
                catch (UnauthorizedAccessException)
                {
                    // Best-effort cleanup.
                }
            }
        }

        foreach (var directory in directoriesToCheck
                     .Where(path => !path.Equals(root, StringComparison.OrdinalIgnoreCase))
                     .OrderByDescending(path => path.Length))
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                if (!Directory.EnumerateFileSystemEntries(directory).Any())
                    Directory.Delete(directory, false);
            }
            catch (IOException)
            {
                // Best-effort cleanup.
            }
            catch (UnauthorizedAccessException)
            {
                // Best-effort cleanup.
            }
        }

        return deleted;
    }

    private int CleanupTempUploads(CancellationToken cancellationToken)
    {
        var tempUploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads_tmp");
        return DeleteExpiredFiles(
            tempUploadsRoot,
            DateTime.UtcNow.Subtract(_maxAge),
            _maxFilesPerRun,
            _maxEntriesPerRun,
            cancellationToken);
    }

    private static TimeSpan GetMaxAge(IConfiguration configuration)
    {
        var maxAgeHoursRaw = GetConfiguredValue(
            configuration,
            "Retention:TempUploadsMaxAgeHours",
            "TEMP_UPLOADS_MAX_AGE_HOURS");
        if (!string.IsNullOrWhiteSpace(maxAgeHoursRaw) &&
            double.TryParse(
                maxAgeHoursRaw,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsedHours) &&
            parsedHours > 0)
        {
            return TimeSpan.FromHours(parsedHours);
        }

        return TimeSpan.FromHours(24);
    }

    private static TimeSpan GetCleanupInterval(IConfiguration configuration)
    {
        var intervalMinutesRaw = GetConfiguredValue(
            configuration,
            "Retention:TempUploadsCleanupIntervalMinutes",
            "TEMP_UPLOADS_CLEAN_INTERVAL_MINUTES");
        if (!string.IsNullOrWhiteSpace(intervalMinutesRaw) &&
            double.TryParse(
                intervalMinutesRaw,
                NumberStyles.Float,
                CultureInfo.InvariantCulture,
                out var parsedMinutes) &&
            parsedMinutes > 0)
        {
            return TimeSpan.FromMinutes(parsedMinutes);
        }

        return TimeSpan.FromHours(1);
    }

    private static int GetPositiveInt(
        IConfiguration configuration,
        string configurationKey,
        string environmentKey,
        int fallback)
    {
        var raw = GetConfiguredValue(configuration, configurationKey, environmentKey);
        return int.TryParse(raw, out var value) && value > 0 ? value : fallback;
    }

    private static string? GetConfiguredValue(
        IConfiguration configuration,
        string configurationKey,
        string environmentKey)
        => configuration[configurationKey] ??
           Environment.GetEnvironmentVariable(environmentKey);
}
