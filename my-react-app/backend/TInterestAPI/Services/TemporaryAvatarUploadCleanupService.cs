using Prometheus;

namespace TInterestAPI.Services;

public sealed class TemporaryAvatarUploadCleanupService : BackgroundService
{
    private static readonly Counter DeletedFiles = Metrics.CreateCounter(
        "tinterest_avatar_temp_files_deleted_total",
        "Expired temporary avatar files removed.");
    private static readonly Counter CleanupFailures = Metrics.CreateCounter(
        "tinterest_avatar_temp_cleanup_failures_total",
        "Temporary avatar cleanup failures.");

    private readonly string _directory;
    private readonly TimeSpan _maxAge;
    private readonly TimeSpan _interval;
    private readonly int _maxFilesPerRun;
    private readonly int _maxEntriesPerRun;
    private readonly ILogger<TemporaryAvatarUploadCleanupService> _logger;

    public TemporaryAvatarUploadCleanupService(
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<TemporaryAvatarUploadCleanupService> logger)
    {
        _directory = Path.Combine(environment.ContentRootPath, "uploads_tmp");
        _maxAge = TimeSpan.FromHours(Math.Max(1, configuration.GetValue("Retention:TempUploadsMaxAgeHours", 24)));
        _interval = TimeSpan.FromMinutes(Math.Max(5, configuration.GetValue("Retention:TempUploadsCleanupIntervalMinutes", 60)));
        _maxFilesPerRun = Math.Max(1, configuration.GetValue("Retention:TempUploadsMaxFilesPerRun", 1000));
        _maxEntriesPerRun = Math.Max(_maxFilesPerRun, configuration.GetValue("Retention:TempUploadsMaxEntriesPerRun", 10000));
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = CleanupExpiredFiles(
                    _directory,
                    DateTime.UtcNow,
                    _maxAge,
                    _maxFilesPerRun,
                    _maxEntriesPerRun);
                DeletedFiles.Inc(deleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                CleanupFailures.Inc();
                _logger.LogWarning(exception, "Temporary avatar upload cleanup failed.");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    public static int CleanupExpiredFiles(
        string directory,
        DateTime utcNow,
        TimeSpan maxAge,
        int maxFiles,
        int maxEntries)
    {
        if (!Directory.Exists(directory))
            return 0;

        var cutoff = utcNow - maxAge;
        var deleted = 0;
        var inspected = 0;
        foreach (var path in Directory.EnumerateFiles(directory, "*", SearchOption.TopDirectoryOnly))
        {
            if (inspected++ >= maxEntries || deleted >= maxFiles)
                break;

            if (File.GetLastWriteTimeUtc(path) >= cutoff)
                continue;

            try
            {
                File.Delete(path);
                deleted++;
            }
            catch (IOException)
            {
                // Retry on the next bounded pass.
            }
            catch (UnauthorizedAccessException)
            {
                // Retry on the next bounded pass.
            }
        }

        return deleted;
    }
}
