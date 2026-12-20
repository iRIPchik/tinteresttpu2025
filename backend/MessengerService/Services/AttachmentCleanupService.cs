using Microsoft.EntityFrameworkCore;
using MessengerService.Data;

namespace MessengerService.Services;

public sealed class AttachmentCleanupService : BackgroundService
{
    private const int DefaultMaxFilesPerRun = 1_000;
    private const int DefaultGraceHours = 24;
    private const int DefaultIntervalMinutes = 60;

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IWebHostEnvironment _environment;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AttachmentCleanupService> _logger;

    public AttachmentCleanupService(
        IServiceScopeFactory scopeFactory,
        IWebHostEnvironment environment,
        IConfiguration configuration,
        ILogger<AttachmentCleanupService> logger)
    {
        _scopeFactory = scopeFactory;
        _environment = environment;
        _configuration = configuration;
        _logger = logger;
    }

    public static async Task<int> DeleteOrphanFilesAsync(
        MessengerDbContext db,
        string uploadsRoot,
        DateTime cutoffUtc,
        int maxFiles,
        CancellationToken cancellationToken)
    {
        if (maxFiles <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxFiles));

        if (!Directory.Exists(uploadsRoot))
            return 0;

        var root = Path.GetFullPath(uploadsRoot)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var rootWithSeparator = root + Path.DirectorySeparatorChar;
        var messagesRoot = Path.Combine(root, "messages");
        if (!Directory.Exists(messagesRoot))
            return 0;

        var candidates = Directory.EnumerateFiles(
                messagesRoot,
                "*",
                SearchOption.AllDirectories)
            .Select(file => new FileInfo(file))
            .Where(info => info.LastWriteTimeUtc < cutoffUtc)
            .Take(maxFiles)
            .ToArray();

        if (candidates.Length == 0)
            return 0;

        var relativePaths = candidates
            .Select(info => Path.GetRelativePath(root, info.FullName).Replace('\\', '/'))
            .ToArray();
        var referencedPaths = (await db.MessageAttachments
                .AsNoTracking()
                .Where(attachment => relativePaths.Contains(attachment.RelativePath))
                .Select(attachment => attachment.RelativePath)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var deleted = 0;
        foreach (var info in candidates)
        {
            cancellationToken.ThrowIfCancellationRequested();

            var fullPath = Path.GetFullPath(info.FullName);
            if (!fullPath.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase))
                continue;

            var relativePath = Path.GetRelativePath(root, fullPath).Replace('\\', '/');
            if (referencedPaths.Contains(relativePath))
                continue;

            try
            {
                File.Delete(fullPath);
                deleted++;
            }
            catch (IOException)
            {
                // Another request may still be finalizing the file.
            }
            catch (UnauthorizedAccessException)
            {
                // Best effort; retry on the next pass.
            }
        }

        return deleted;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = TimeSpan.FromMinutes(Math.Max(
            1,
            _configuration.GetValue("Retention:AttachmentCleanupIntervalMinutes", DefaultIntervalMinutes)));

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var deleted = await CleanupOnceAsync(stoppingToken);
                if (deleted > 0)
                    _logger.LogInformation("Removed {Count} orphan attachment files.", deleted);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to clean orphan attachment files.");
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
        var graceHours = Math.Max(
            1,
            _configuration.GetValue("Retention:AttachmentOrphanGraceHours", DefaultGraceHours));
        var maxFiles = Math.Max(
            1,
            _configuration.GetValue("Retention:AttachmentCleanupMaxFilesPerRun", DefaultMaxFilesPerRun));

        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessengerDbContext>();
        var uploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads");
        return await DeleteOrphanFilesAsync(
            db,
            uploadsRoot,
            DateTime.UtcNow.AddHours(-graceHours),
            maxFiles,
            cancellationToken);
    }
}
