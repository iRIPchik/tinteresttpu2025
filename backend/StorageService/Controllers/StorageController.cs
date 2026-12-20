using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using StorageService;
using StorageService.Services;

namespace StorageService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StorageController : ControllerBase
{
    private readonly IWebHostEnvironment _env;
    private readonly IConfiguration _configuration;
    private const string InternalApiKeyHeader = "X-Internal-Api-Key";
    private const string OwnerIdHeader = "X-Storage-Owner-Id";

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };
    private static readonly HashSet<string> AllowedFolders = new(StringComparer.OrdinalIgnoreCase)
    {
        "avatars", "uploads"
    };

    public StorageController(IWebHostEnvironment env, IConfiguration? configuration = null)
    {
        _env = env;
        _configuration = configuration ?? new ConfigurationBuilder().Build();
    }

    [HttpPost("upload")]
    [EnableRateLimiting(StorageRateLimitingConfiguration.InternalStoragePolicy)]
    [RequestSizeLimit(100 * 1024 * 1024)]
    public async Task<IActionResult> Upload([FromForm] IFormFile? file, [FromQuery] string folder = "uploads", [FromQuery] string? subfolder = null, [FromQuery] bool preserveFileName = false)
    {
        if (!IsAuthorizedInternalRequest())
            return Unauthorized();

        if (!IsOwnerAuthorized(folder, subfolder))
            return Forbid();

        if (file == null || file.Length == 0)
        {
            return BadRequest("Файл обязателен");
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return BadRequest("Недопустимый формат файла");
        }

        if (!TryBuildSafePath(folder, subfolder, out var storageRoot, out var targetFolder))
            return BadRequest("Недопустимый путь хранения");

        Directory.CreateDirectory(targetFolder);

        var fileName = preserveFileName ? Path.GetFileName(file.FileName) : $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(targetFolder, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        var relativePath = string.IsNullOrWhiteSpace(subfolder)
            ? $"/{folder.Trim()}/{fileName}"
            : $"/{folder.Trim()}/{subfolder.Trim()}/{fileName}";

        return Ok(new
        {
            url = relativePath,
            fileName
        });
    }

    [HttpDelete("delete")]
    [EnableRateLimiting(StorageRateLimitingConfiguration.InternalStoragePolicy)]
    public IActionResult Delete([FromQuery] string path)
    {
        if (!IsAuthorizedInternalRequest())
            return Unauthorized();

        if (string.IsNullOrWhiteSpace(path))
        {
            return BadRequest("Путь обязателен");
        }

        if (!IsOwnerAuthorizedForPath(path))
            return Forbid();

        var storageRoot = Path.Combine(_env.ContentRootPath, "storage");
        var relative = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var fullRoot = Path.GetFullPath(storageRoot)
            .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fullPath = Path.GetFullPath(Path.Combine(storageRoot, relative));

        if (fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) &&
            System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
            return Ok(new { message = "Файл удален" });
        }

        return NotFound(new { message = "Файл не найден" });
    }

    [HttpGet("inventory")]
    [EnableRateLimiting(StorageRateLimitingConfiguration.InternalStoragePolicy)]
    public IActionResult Inventory(
        [FromQuery] string folder = "uploads",
        [FromQuery] string? subfolder = null,
        [FromQuery] DateTime? olderThanUtc = null,
        [FromQuery] int maxEntries = 1000,
        [FromQuery] int? maxScanEntries = null)
    {
        if (!IsAuthorizedInternalRequest() || !IsInventoryAuthorized(folder, subfolder))
            return Unauthorized();
        if (!TryBuildSafePath(folder, subfolder, out var storageRoot, out var targetFolder))
            return BadRequest("Недопустимый путь хранения");

        maxEntries = Math.Clamp(maxEntries, 1, 10_000);
        var scanLimit = Math.Clamp(
            maxScanEntries ?? Math.Min(50_000, checked(maxEntries * 4)),
            maxEntries,
            50_000);
        var cutoff = olderThanUtc ?? DateTime.UtcNow;
        var files = new List<StorageInventoryItem>(Math.Min(maxEntries, 256));
        if (!Directory.Exists(targetFolder))
            return Ok(files);

        var enumeration = EnumerateFilesWithoutReparsePoints(targetFolder, scanLimit);
        if (enumeration.ScanLimitReached)
            return StatusCode(StatusCodes.Status503ServiceUnavailable, "Storage inventory scan limit reached.");

        foreach (var path in enumeration.Files)
        {
            if (files.Count >= maxEntries)
                break;
            if (IsReparsePoint(path))
                continue;
            var lastWriteTimeUtc = System.IO.File.GetLastWriteTimeUtc(path);
            if (lastWriteTimeUtc >= cutoff)
                continue;
            var relativePath = Path.GetRelativePath(storageRoot, path).Replace('\\', '/');
            files.Add(new StorageInventoryItem($"/{relativePath}", lastWriteTimeUtc, new FileInfo(path).Length));
        }

        return Ok(files);
    }

    private static (IReadOnlyList<string> Files, bool ScanLimitReached) EnumerateFilesWithoutReparsePoints(
        string root,
        int maxScannedEntries)
    {
        var pending = new Stack<string>();
        var files = new List<string>();
        pending.Push(root);
        var scanned = 0;
        while (pending.Count > 0)
        {
            var directory = pending.Pop();
            if (IsReparsePoint(directory))
                continue;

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
                if (scanned >= maxScannedEntries)
                    return (files, true);
                scanned++;
                if (Directory.Exists(entry))
                {
                    if (!IsReparsePoint(entry))
                        pending.Push(entry);
                }
                else if (System.IO.File.Exists(entry) && !IsReparsePoint(entry))
                {
                    files.Add(entry);
                }
            }
        }

        return (files, false);
    }


    private bool IsAuthorizedInternalRequest()
    {
        if (!_configuration.GetValue("Security:RequireInternalStorageAuth", false))
            return true;

        var apiKey = _configuration["InternalAuth:ApiKey"];
        var messengerStorageApiKey = _configuration["InternalAuth:MessengerStorageApiKey"];
        return Request.Headers.TryGetValue(InternalApiKeyHeader, out var providedKey) &&
            ((!string.IsNullOrWhiteSpace(apiKey) &&
              string.Equals(providedKey.ToString(), apiKey, StringComparison.Ordinal)) ||
             (!string.IsNullOrWhiteSpace(messengerStorageApiKey) &&
              string.Equals(providedKey.ToString(), messengerStorageApiKey, StringComparison.Ordinal)));
    }

    private bool IsOwnerAuthorized(string? folder, string? subfolder)
    {
        if (!_configuration.GetValue("Security:RequireStorageOwnerAuthorization", false))
            return true;

        if (!Request.Headers.TryGetValue(OwnerIdHeader, out var ownerId) ||
            string.IsNullOrWhiteSpace(ownerId))
            return false;

        var normalizedFolder = folder?.Trim() ?? string.Empty;
        var normalizedSubfolder = subfolder?.Trim() ?? string.Empty;
        var providedKey = Request.Headers[InternalApiKeyHeader].ToString();
        if (normalizedFolder.Equals("avatars", StringComparison.OrdinalIgnoreCase))
        {
            var ownerFolder = normalizedSubfolder
                .Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries)
                .FirstOrDefault();
            return string.Equals(
                       providedKey,
                       _configuration["InternalAuth:ApiKey"],
                       StringComparison.Ordinal) &&
                   string.Equals(ownerFolder, ownerId.ToString(), StringComparison.Ordinal);
        }

        return string.Equals(
                   providedKey,
                   _configuration["InternalAuth:MessengerStorageApiKey"],
                   StringComparison.Ordinal) &&
               string.Equals(ownerId.ToString(), "messenger-service", StringComparison.Ordinal) &&
               normalizedFolder.Equals("uploads", StringComparison.OrdinalIgnoreCase) &&
               !string.IsNullOrWhiteSpace(normalizedSubfolder);
    }

    private bool IsOwnerAuthorizedForPath(string path)
    {
        if (!_configuration.GetValue("Security:RequireStorageOwnerAuthorization", false))
            return true;

        if (!Request.Headers.TryGetValue(OwnerIdHeader, out var ownerId) ||
            string.IsNullOrWhiteSpace(ownerId))
            return false;

        var segments = path.TrimStart('/').Split(
            ['/', '\\'],
            StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length < 2)
            return false;

        var providedKey = Request.Headers[InternalApiKeyHeader].ToString();
        if (segments[0].Equals("avatars", StringComparison.OrdinalIgnoreCase))
            return string.Equals(
                       providedKey,
                       _configuration["InternalAuth:ApiKey"],
                       StringComparison.Ordinal) &&
                   (string.Equals(segments[1], ownerId.ToString(), StringComparison.Ordinal) ||
                    string.Equals(ownerId, "api-reconciler", StringComparison.Ordinal));

        return string.Equals(
                   providedKey,
                   _configuration["InternalAuth:MessengerStorageApiKey"],
                   StringComparison.Ordinal) &&
               string.Equals(ownerId.ToString(), "messenger-service", StringComparison.Ordinal) &&
               segments[0].Equals("uploads", StringComparison.OrdinalIgnoreCase);
    }

    private bool IsInventoryAuthorized(string? folder, string? subfolder)
    {
        if (!string.IsNullOrWhiteSpace(subfolder))
            return false;
        var normalizedFolder = folder?.Trim() ?? string.Empty;
        var providedKey = Request.Headers[InternalApiKeyHeader].ToString();
        var ownerId = Request.Headers[OwnerIdHeader].ToString();
        if (normalizedFolder.Equals("avatars", StringComparison.OrdinalIgnoreCase))
        {
            return string.Equals(providedKey, _configuration["InternalAuth:ApiKey"], StringComparison.Ordinal) &&
                   string.Equals(ownerId, "api-reconciler", StringComparison.Ordinal);
        }
        return normalizedFolder.Equals("uploads", StringComparison.OrdinalIgnoreCase) &&
               string.Equals(providedKey, _configuration["InternalAuth:MessengerStorageApiKey"], StringComparison.Ordinal) &&
               string.Equals(ownerId, "messenger-service", StringComparison.Ordinal);
    }

    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (System.IO.File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch (FileNotFoundException)
        {
            return true;
        }
        catch (DirectoryNotFoundException)
        {
            return true;
        }
    }


    private bool TryBuildSafePath(
        string? folder,
        string? subfolder,
        out string storageRoot,
        out string targetFolder)
    {
        storageRoot = string.Empty;
        targetFolder = string.Empty;

        var normalizedFolder = folder?.Trim() ?? string.Empty;
        var normalizedSubfolder = subfolder?.Trim();

        if (!AllowedFolders.Contains(normalizedFolder) ||
            normalizedFolder.Contains(Path.DirectorySeparatorChar) ||
            normalizedFolder.Contains(Path.AltDirectorySeparatorChar) ||
            normalizedFolder.Contains("..", StringComparison.Ordinal))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(normalizedSubfolder) &&
            !IsSafeRelativePath(normalizedSubfolder))
        {
            return false;
        }

        storageRoot = Path.GetFullPath(Path.Combine(_env.ContentRootPath, "storage"));
        targetFolder = string.IsNullOrWhiteSpace(normalizedSubfolder)
            ? Path.GetFullPath(Path.Combine(storageRoot, normalizedFolder))
            : Path.GetFullPath(Path.Combine(storageRoot, normalizedFolder, normalizedSubfolder));

        var rootWithSeparator = storageRoot.TrimEnd(Path.DirectorySeparatorChar) +
            Path.DirectorySeparatorChar;
        return targetFolder.StartsWith(rootWithSeparator, StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsSafeRelativePath(string value)
    {
        if (Path.IsPathRooted(value))
            return false;

        var segments = value.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
        return segments.Length > 0 &&
            segments.All(segment =>
                segment is not "." and not ".." &&
                !segment.Contains(':') &&
                !segment.Any(Path.GetInvalidFileNameChars().Contains));
    }
}
