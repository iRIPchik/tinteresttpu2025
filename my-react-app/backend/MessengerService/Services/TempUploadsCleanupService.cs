using System.Globalization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MessengerService.Services;

public class TempUploadsCleanupService : BackgroundService
{
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<TempUploadsCleanupService> _logger;
    private readonly TimeSpan _interval;
    private readonly TimeSpan _maxAge;

    public TempUploadsCleanupService(
        IWebHostEnvironment environment,
        ILogger<TempUploadsCleanupService> logger)
    {
        _environment = environment;
        _logger = logger;
        _interval = GetCleanupInterval();
        _maxAge = GetMaxAge();
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                CleanupTempUploads();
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

    private void CleanupTempUploads()
    {
        var tempUploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads_tmp");
        Directory.CreateDirectory(tempUploadsRoot);

        var cutoff = DateTime.UtcNow.Subtract(_maxAge);

        foreach (var file in Directory.EnumerateFiles(tempUploadsRoot, "*", SearchOption.AllDirectories))
        {
            try
            {
                if (File.GetLastWriteTimeUtc(file) < cutoff)
                {
                    File.Delete(file);
                }
            }
            catch
            {
                // Best-effort cleanup.
            }
        }

        foreach (var directory in Directory
                     .EnumerateDirectories(tempUploadsRoot, "*", SearchOption.AllDirectories)
                     .OrderByDescending(path => path.Length))
        {
            try
            {
                if (!Directory.EnumerateFileSystemEntries(directory).Any())
                {
                    Directory.Delete(directory, false);
                }
            }
            catch
            {
                // Best-effort cleanup.
            }
        }
    }

    private static TimeSpan GetMaxAge()
    {
        var maxAgeHoursRaw = Environment.GetEnvironmentVariable("TEMP_UPLOADS_MAX_AGE_HOURS");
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

    private static TimeSpan GetCleanupInterval()
    {
        var intervalMinutesRaw = Environment.GetEnvironmentVariable("TEMP_UPLOADS_CLEAN_INTERVAL_MINUTES");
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
}
