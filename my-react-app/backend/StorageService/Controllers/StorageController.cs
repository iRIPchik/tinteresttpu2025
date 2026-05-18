using Microsoft.AspNetCore.Mvc;

namespace StorageService.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StorageController : ControllerBase
{
    private readonly IWebHostEnvironment _env;

    private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".gif", ".webp"
    };

    public StorageController(IWebHostEnvironment env)
    {
        _env = env;
    }

    [HttpPost("upload")]
    [RequestSizeLimit(100 * 1024 * 1024)]
    public async Task<IActionResult> Upload([FromForm] IFormFile? file, [FromQuery] string folder = "uploads", [FromQuery] string? subfolder = null, [FromQuery] bool preserveFileName = false)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest("Файл обязателен");
        }

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(ext) || !AllowedExtensions.Contains(ext))
        {
            return BadRequest("Недопустимый формат файла");
        }

        var storageRoot = Path.Combine(_env.ContentRootPath, "storage");
        var targetFolder = Path.Combine(storageRoot, folder);

        if (!string.IsNullOrWhiteSpace(subfolder))
        {
            targetFolder = Path.Combine(targetFolder, subfolder);
        }

        Directory.CreateDirectory(targetFolder);

        var fileName = preserveFileName ? Path.GetFileName(file.FileName) : $"{Guid.NewGuid():N}{ext}";
        var fullPath = Path.Combine(targetFolder, fileName);

        await using (var stream = new FileStream(fullPath, FileMode.Create))
        {
            await file.CopyToAsync(stream);
        }

        var relativePath = string.IsNullOrWhiteSpace(subfolder)
            ? $"/{folder}/{fileName}"
            : $"/{folder}/{subfolder}/{fileName}";

        return Ok(new
        {
            url = relativePath,
            fileName
        });
    }

    [HttpDelete("delete")]
    public IActionResult Delete([FromQuery] string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return BadRequest("Путь обязателен");
        }

        var relative = path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        var storageRoot = Path.Combine(_env.ContentRootPath, "storage");
        var fullPath = Path.GetFullPath(Path.Combine(storageRoot, relative));

        if (fullPath.StartsWith(storageRoot, StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
            return Ok(new { message = "Файл удален" });
        }

        return NotFound(new { message = "Файл не найден" });
    }
}
