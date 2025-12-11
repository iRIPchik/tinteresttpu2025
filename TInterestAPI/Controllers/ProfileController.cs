using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using TInterestAPI.Data;
using System.IO;
using System.Text.Json;
using TInterestAPI.Models;

namespace TInterestAPI.Controllers;

//
// Контроллер управления профилем пользователя
// 
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class ProfileController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _env;

    public ProfileController(UserManager<ApplicationUser> userManager, IWebHostEnvironment env)
    {
        _userManager = userManager;
        _env = env;
    }

    // 1️⃣ Получить профиль текущего пользователя
    [HttpGet("me")]
    public async Task<IActionResult> GetProfile()
    {
        var user = await GetCurrentUserAsync();

        int? age = null;
        if (user.BirthDate.HasValue)
        {
            var birthDate = user.BirthDate.Value;  // DateOnly
            var today = DateOnly.FromDateTime(DateTime.UtcNow);  // сегодняшняя дата как DateOnly

            age = today.Year - birthDate.Year;

            // Если день рождения ещё не был в этом году — уменьшаем возраст на 1
            if (birthDate.Month > today.Month ||
                (birthDate.Month == today.Month && birthDate.Day > today.Day))
            {
                age--;
            }
        }

        return Ok(new
        {
            user.Id,
            user.Email,
            user.FirstName,
            user.LastName,
            user.Nickname,
            user.Bio,
            user.City,
            user.JobTitle,
            user.BirthDate,
            Age = age,
            AvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg",
            user.RegisteredAt
        });
    }

    // 2️⃣ Обновление профиля
    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
    {
        var user = await GetCurrentUserAsync();

        if (!string.IsNullOrWhiteSpace(dto.FirstName)) user.FirstName = dto.FirstName.Trim();
        if (!string.IsNullOrWhiteSpace(dto.LastName)) user.LastName = dto.LastName.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Nickname)) user.Nickname = dto.Nickname.Trim();
        if (!string.IsNullOrWhiteSpace(dto.Bio)) user.Bio = dto.Bio.Trim();
        if (!string.IsNullOrWhiteSpace(dto.City)) user.City = dto.City.Trim();

        if (dto.JobTitle != null)
        {
            user.JobTitle = dto.JobTitle.Trim().Length > 100
                ? dto.JobTitle.Trim().Substring(0, 100)
                : dto.JobTitle.Trim();
        }

        if (dto.BirthDate.HasValue)
        {
            var birthDate = dto.BirthDate.Value;
            var today = DateOnly.FromDateTime(DateTime.UtcNow);

            var calculatedAge = today.Year - birthDate.Year;
            if (birthDate.Month > today.Month ||
                (birthDate.Month == today.Month && birthDate.Day > today.Day))
            {
                calculatedAge--;
            }

            if (calculatedAge < 18)
                return BadRequest("Возраст должен быть не менее 18 лет.");
            if (calculatedAge > 100)
                return BadRequest("Возраст не может быть больше 100 лет.");

            user.BirthDate = birthDate;
        }

        if (dto.Bio != null)
        {
            var trimmedBio = dto.Bio.Trim();
            user.Bio = trimmedBio.Length > 1000
                ? trimmedBio.Substring(0, 1000)
                : trimmedBio;
        }

        if (!string.IsNullOrWhiteSpace(dto.City))
        {
            user.City = dto.City.Trim();
        }

        var result = await _userManager.UpdateAsync(user);
        return result.Succeeded
            ? Ok(new { message = "Профиль обновлён" })
            : BadRequest(result.Errors);
    }

    // 3️⃣ Кэширование городов для автодополнения
    private static List<string> _citiesCache = new(); // пустой список для кэширования

    private List<string> GetCities()
    {
        if (_citiesCache.Count > 0)
            return _citiesCache;

        var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "cities.json");

        try
        {
            if (!System.IO.File.Exists(path))
            {
                _citiesCache = new List<string> { "Москва", "Санкт-Петербург", "Екатеринбург" };
                return _citiesCache;
            }

            var json = System.IO.File.ReadAllText(path);
            var cityObjects = JsonSerializer.Deserialize<List<CityData>>(json) ?? new List<CityData>();

            _citiesCache = cityObjects
                .Where(c => !string.IsNullOrWhiteSpace(c.name))
                .Select(c => c.region?.name != null && c.name != c.region.name
                    ? $"{c.name}, {c.region.name}"
                    : c.name!)
                .Distinct()
                .OrderBy(c => c)
                .ToList();
        }
        catch
        {
            _citiesCache = new List<string> { "Москва", "Санкт-Петербург", "Екатеринбург" };
        }

        return _citiesCache;
    }

    // 4️⃣ Автодополнение городов
    [HttpGet("cities")]
    public IActionResult GetCitySuggestions([FromQuery] string q = "")
    {
        if (string.IsNullOrWhiteSpace(q) || q.Length < 2)
            return Ok(Array.Empty<string>());

        var query = q.Trim().ToLowerInvariant();
        var cities = GetCities();

        var suggestions = cities
            .Where(c => c.ToLowerInvariant().Contains(query))
            .OrderBy(c => c.ToLowerInvariant().IndexOf(query))
            .ThenBy(c => c)
            .Take(15)
            .ToArray();

        return Ok(suggestions);
    }

    // 5️⃣ Загрузка аватара
    [HttpPost("avatar")]
    public async Task<IActionResult> UploadAvatar(IFormFile file)
    {
        if (file == null || file.Length == 0) return BadRequest("Файл обязателен");
        if (file.Length > 5 * 1024 * 1024) return BadRequest("Максимум 5 МБ");
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!new[] { ".jpg", ".jpeg", ".png", ".gif", ".webp" }.Contains(ext))
            return BadRequest("Только изображения");

        var user = await GetCurrentUserAsync();
        var avatarsPath = Path.Combine(_env.WebRootPath, "avatars");
        Directory.CreateDirectory(avatarsPath);

        var fileName = $"{user.Id}{ext}";
        var fullPath = Path.Combine(avatarsPath, fileName);

        using (var stream = new FileStream(fullPath, FileMode.Create))
            await file.CopyToAsync(stream);

        user.AvatarUrl = $"/avatars/{fileName}";
        await _userManager.UpdateAsync(user);

        return Ok(new { avatarUrl = user.AvatarUrl });
    }

    // 6️⃣ Вспомогательный метод для получения текущего пользователя
    private Task<ApplicationUser> GetCurrentUserAsync()
        => _userManager.GetUserAsync(User);
}

// DTO для обновления профиля
public class UpdateProfileDto
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Nickname { get; set; }
    public string? Bio { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? JobTitle { get; set; }
    public string? City { get; set; }
}
