using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using TInterestAPI.Data;
using TInterestAPI.Services;

namespace TInterestAPI.Controllers;

[ApiController]
[Route("api/media")]
public class MediaController : ControllerBase
{
    private static readonly HashSet<string> AllowedAvatarExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".gif",
        ".webp"
    };

    private readonly IWebHostEnvironment _env;
    private readonly ILogger<MediaController> _logger;
    private readonly AppDbContext _db;

    public MediaController(IWebHostEnvironment env, ILogger<MediaController> logger, AppDbContext db)
    {
        _env = env;
        _logger = logger;
        _db = db;
    }

    [AllowAnonymous]
    [HttpGet("avatar-thumb")]
    public async Task<IActionResult> GetAvatarThumb(
        [FromQuery] string url,
        [FromQuery] int size = 512,
        [FromQuery] string fit = "cover",
        [FromQuery] double? fx = null,
        [FromQuery] double? fy = null)
    {
        if (string.IsNullOrWhiteSpace(url))
            return BadRequest("url is required");

        var cleanUrl = StripQuery(url).Trim();
        if (!cleanUrl.StartsWith("/avatars/", StringComparison.Ordinal))
            return BadRequest("Only /avatars/* is supported");

        size = Math.Clamp(size, 64, 1024);
        fit = NormalizeFit(fit);

        var avatarsRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "avatars"));
        var relativePath = cleanUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var sourcePath = Path.GetFullPath(Path.Combine(_env.WebRootPath, relativePath));

        if (!sourcePath.StartsWith(avatarsRoot, StringComparison.Ordinal))
            return BadRequest("Invalid url path");

        if (!System.IO.File.Exists(sourcePath))
            return NotFound();

        var ext = Path.GetExtension(sourcePath);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedAvatarExtensions.Contains(ext))
            return BadRequest("Unsupported avatar file type");

        var sourceInfo = new FileInfo(sourcePath);
        var cacheDir = Path.Combine(_env.WebRootPath, "avatars", ".thumbs", size.ToString());
        Directory.CreateDirectory(cacheDir);
        var focal = await ResolveFocalPointAsync(cleanUrl, fx, fy);

        var cacheKey = BuildCacheKey(cleanUrl, size, fit, focal.X, focal.Y);
        var cachePath = Path.Combine(cacheDir, $"{cacheKey}.jpg");

        try
        {
            var needsRebuild = !System.IO.File.Exists(cachePath) ||
                               System.IO.File.GetLastWriteTimeUtc(cachePath) < sourceInfo.LastWriteTimeUtc;

            if (needsRebuild)
            {
                using var image = SkiaImageProcessing.DecodeOriented(sourcePath);
                using var thumbnail = string.Equals(fit, "contain", StringComparison.Ordinal)
                    ? BuildContainThumbnail(image, size)
                    : BuildCoverThumbnail(image, size, focal.X, focal.Y);

                var temporaryPath = $"{cachePath}.{Guid.NewGuid():N}.tmp";
                try
                {
                    await SkiaImageProcessing.SaveAsync(
                        thumbnail,
                        temporaryPath,
                        SKEncodedImageFormat.Jpeg,
                        quality: 74,
                        HttpContext.RequestAborted);
                    System.IO.File.Move(temporaryPath, cachePath, overwrite: true);
                }
                finally
                {
                    if (System.IO.File.Exists(temporaryPath))
                        System.IO.File.Delete(temporaryPath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to build avatar thumbnail for {AvatarUrl}", cleanUrl);
            return StatusCode(500, "Failed to build avatar thumbnail");
        }

        var cacheInfo = new FileInfo(cachePath);
        Response.Headers.CacheControl = "public, max-age=604800, stale-while-revalidate=86400";
        Response.Headers.ETag = $"\"{cacheInfo.Length:x}-{cacheInfo.LastWriteTimeUtc.Ticks:x}\"";

        return PhysicalFile(cachePath, "image/jpeg");
    }

    private static string StripQuery(string url)
    {
        var idx = url.IndexOf('?', StringComparison.Ordinal);
        return idx >= 0 ? url[..idx] : url;
    }

    private static string NormalizeFit(string fit)
    {
        if (string.Equals(fit, "contain", StringComparison.OrdinalIgnoreCase))
            return "contain";

        return "cover";
    }

    private async Task<(double X, double Y)> ResolveFocalPointAsync(string cleanUrl, double? fx, double? fy)
    {
        if (fx.HasValue && fy.HasValue)
        {
            return (Clamp01(fx.Value), Clamp01(fy.Value));
        }

        var avatar = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => a.Url == cleanUrl)
            .OrderByDescending(a => a.IsPrimary)
            .Select(a => new { a.FocalPointX, a.FocalPointY })
            .FirstOrDefaultAsync();

        if (avatar == null)
            return (0.5d, 0.22d);

        return (Clamp01(avatar.FocalPointX), Clamp01(avatar.FocalPointY));
    }

    private static SKRectI BuildFocalSquareCrop(int width, int height, double focalX, double focalY)
    {
        if (width <= 0 || height <= 0)
            return new SKRectI(0, 0, Math.Max(width, 1), Math.Max(height, 1));

        if (width == height)
            return new SKRectI(0, 0, width, height);

        if (width > height)
        {
            var side = height;
            var x = (int)Math.Round(width * focalX - side / 2d);
            x = Math.Clamp(x, 0, width - side);
            return new SKRectI(x, 0, x + height, height);
        }

        var sidePortrait = width;
        var y = (int)Math.Round(height * focalY - sidePortrait / 2d);
        y = Math.Clamp(y, 0, height - sidePortrait);
        return new SKRectI(0, y, sidePortrait, y + sidePortrait);
    }

    private static SKBitmap BuildContainThumbnail(SKBitmap source, int size)
    {
        if (source.Width <= size && source.Height <= size)
            return source.Copy();

        var scale = Math.Min((double)size / source.Width, (double)size / source.Height);
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        return SkiaImageProcessing.Resize(source, width, height);
    }

    private static SKBitmap BuildCoverThumbnail(
        SKBitmap source,
        int size,
        double focalX,
        double focalY)
    {
        var crop = BuildFocalSquareCrop(source.Width, source.Height, focalX, focalY);
        return SkiaImageProcessing.CropAndResize(
            source,
            crop,
            size,
            size);
    }

    private static string BuildCacheKey(string cleanUrl, int size, string fit, double focalX, double focalY)
    {
        var focalXKey = focalX.ToString("F4", CultureInfo.InvariantCulture);
        var focalYKey = focalY.ToString("F4", CultureInfo.InvariantCulture);
        var bytes = Encoding.UTF8.GetBytes($"v3|{cleanUrl}|{size}|{fit}|{focalXKey}|{focalYKey}");
        var hash = SHA256.HashData(bytes);
        return Convert.ToHexString(hash);
    }

    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);
}
