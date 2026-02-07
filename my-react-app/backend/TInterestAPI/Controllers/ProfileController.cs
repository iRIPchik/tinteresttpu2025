using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IO;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using TInterestAPI.Data;
using TInterestAPI.Models;
using TInterestAPI.Services;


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
    private readonly AppDbContext _db;

    public ProfileController(
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment env,
        AppDbContext db)
    {
        _userManager = userManager;
        _env = env;
        _db = db;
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

        var userId = user.Id;

        // ✅ Количество друзей
        var friendsCount = await _db.Friendships
            .CountAsync(f => f.UserId1 == userId || f.UserId2 == userId);

        // ✅ Ответы анкеты (без "Другое")
        var answers = await _db.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .ToListAsync();

        // Карта OptionId -> Text
        var optionTextById = OnboardingData.Questions
            .SelectMany(q => q.Options)
            .GroupBy(o => o.Id)
            .ToDictionary(g => g.Key, g => g.First().Text);

        var onboarding = answers
            .Select(a =>
            {
                OnboardingData.OtherOptionIds.TryGetValue(a.QuestionId, out var otherOptionId);

                var filtered = a.SelectedOptionIds
                    .Where(id => id != otherOptionId) // убираем "Другое"
                    .Distinct()
                    .ToList();

                return new
                {
                    QuestionId = a.QuestionId,
                    Selected = filtered.Select(id => new
                    {
                        Id = id,
                        Text = optionTextById.TryGetValue(id, out var text) ? text : $"Option #{id}"
                    }).ToArray()
                };
            })
            .Where(x => x.Selected.Length > 0) // если после фильтра ничего нет — не возвращаем вопрос
            .OrderBy(x => x.QuestionId)
            .ToArray();

        var photos = await _db.UserAvatars
            .Where(a => a.UserId == userId)
            // .OrderByDescending(a => a.IsPrimary) // Removed to just show by Date Added
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new { a.Id, a.Url, a.IsPrimary })
            .ToListAsync();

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
            FriendsCount = friendsCount,
            Onboarding = onboarding,
            AvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg",
            Photos = photos,
            user.RegisteredAt
        });
    }

    // ✅ Публичный профиль другого пользователя по никнейму
    [HttpGet("by-id/{id}")]
    [Authorize] // можно оставить; если хотите публично — уберите Authorize только с этого метода
    public async Task<IActionResult> GetProfileById(string id)
    {
        if (string.IsNullOrWhiteSpace(id))
            return BadRequest("Id обязателен");

        var currentUser = await GetCurrentUserAsync();


        var user = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == id);

        if (user == null)
            return NotFound("Пользователь не найден");

        // если запросили себя — можно вернуть редирект/тот же формат
        if (user.Id == currentUser.Id)
            return await GetProfile();

        if (await IsBlockedAsync(currentUser.Id, user.Id))
        {
            return Ok(new
            {
                user.Id,
                user.FirstName,
                user.LastName,
                user.Nickname,
                AvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg"
            });
        }

        // ✅ FriendsCount
        var friendsCount = await _db.Friendships
            .CountAsync(f => f.UserId1 == user.Id || f.UserId2 == user.Id);

        // ✅ Onboarding (без "Другое")
        var answers = await _db.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == user.Id)
            .ToListAsync();

        var optionTextById = OnboardingData.Questions
            .SelectMany(q => q.Options)
            .GroupBy(o => o.Id)
            .ToDictionary(g => g.Key, g => g.First().Text);

        int? age = null;
        if (user.BirthDate.HasValue)
        {
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            var birthDate = user.BirthDate.Value;

            age = today.Year - birthDate.Year;
            if (birthDate.Month > today.Month ||
                (birthDate.Month == today.Month && birthDate.Day > today.Day))
                age--;
        }

        var onboarding = answers
            .Select(a =>
            {
                OnboardingData.OtherOptionIds.TryGetValue(a.QuestionId, out var otherOptionId);

                var filtered = a.SelectedOptionIds
                    .Where(id => id != otherOptionId)
                    .Distinct()
                    .ToList();

                return new
                {
                    QuestionId = a.QuestionId,
                    Selected = filtered.Select(id => new
                    {
                        Id = id,
                        Text = optionTextById.TryGetValue(id, out var text) ? text : $"Option #{id}"
                    }).ToArray()
                };
            })
            .Where(x => x.Selected.Length > 0)
            .OrderBy(x => x.QuestionId)
            .ToArray();

        var photos = await _db.UserAvatars
            .Where(a => a.UserId == user.Id)
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new { a.Id, a.Url, a.IsPrimary })
            .ToListAsync();

        return Ok(new
        {
            user.FirstName,
            user.LastName,
            user.Nickname,
            user.Bio,
            user.City,
            user.JobTitle,
            user.BirthDate,
            Age = age,
            AvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg",
            FriendsCount = friendsCount,
            Onboarding = onboarding,
            Photos = photos
        });
    }


    // 2️⃣ Обновление профиля
    [HttpPut("me")]
    public async Task<IActionResult> UpdateProfile([FromBody] UpdateProfileDto dto)
    {
        var user = await GetCurrentUserAsync();

        if (!string.IsNullOrWhiteSpace(dto.FirstName)) user.FirstName = dto.FirstName.Trim();
        if (!string.IsNullOrWhiteSpace(dto.LastName)) user.LastName = dto.LastName.Trim();
        if (dto.Nickname != null)
        {
            string normalized;
            try
            {
                normalized = NormalizeNicknameOrThrow(dto.Nickname);
            }
            catch (ArgumentException ex)
            {
                return BadRequest(ex.Message);
            }

            // если ник меняется — проверить уникальность
            if (!string.Equals(user.Nickname, normalized, StringComparison.Ordinal))
            {
                var taken = await _userManager.Users
                    .AsNoTracking()
                    .AnyAsync(u => u.Nickname == normalized && u.Id != user.Id);

                if (taken)
                    return BadRequest("Этот никнейм уже занят. Выберите другой.");

                user.Nickname = normalized;
            }
        }

        if (!string.IsNullOrWhiteSpace(dto.Bio)) 
        {
             var trimmedBio = dto.Bio.Trim();
             user.Bio = trimmedBio.Length > 1000 ? trimmedBio.Substring(0, 1000) : trimmedBio;
        }
        if (!string.IsNullOrWhiteSpace(dto.City)) user.City = dto.City.Trim();
        if (!string.IsNullOrWhiteSpace(dto.PhoneNumber)) user.PhoneNumber = dto.PhoneNumber.Trim();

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

        try
        {
            // 1) Пытаемся прочитать как физический файл (Debug/обычный publish без single-file)
            var filePath = Path.Combine(AppContext.BaseDirectory, "Data", "cities.json");
            if (!System.IO.File.Exists(filePath))
            {
                // иногда папка у вас может быть "data" в проекте
                var altPath = Path.Combine(AppContext.BaseDirectory, "data", "cities.json");
                if (System.IO.File.Exists(altPath))
                    filePath = altPath;
                else
                    filePath = string.Empty;
            }

            string json;

            if (!string.IsNullOrEmpty(filePath))
            {
                json = System.IO.File.ReadAllText(filePath);
            }
            else
            {
                // 2) Single-file: читаем как EmbeddedResource
                var asm = Assembly.GetExecutingAssembly();

                // Ищем ресурс, заканчивающийся на ".Data.cities.json" или ".data.cities.json"
                var resourceName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n =>
                        n.EndsWith(".Data.cities.json", StringComparison.OrdinalIgnoreCase) ||
                        n.EndsWith(".data.cities.json", StringComparison.OrdinalIgnoreCase));

                if (resourceName == null)
                    throw new FileNotFoundException("Embedded resource cities.json not found");

                using var stream = asm.GetManifestResourceStream(resourceName);
                if (stream == null)
                    throw new FileNotFoundException($"Embedded resource stream not found: {resourceName}");

                using var reader = new StreamReader(stream);
                json = reader.ReadToEnd();
            }

            var cityObjects = JsonSerializer.Deserialize<List<CityData>>(json) ?? new List<CityData>();

            _citiesCache = cityObjects
    .Where(c => !string.IsNullOrWhiteSpace(c.name))
    .Select(c =>
    {
        var region = c.region?.fullname;        // ✅ полное имя
        if (string.IsNullOrWhiteSpace(region))
            region = c.region?.name;           // fallback

        if (!string.IsNullOrWhiteSpace(region) &&
            !string.Equals(c.name, region, StringComparison.OrdinalIgnoreCase))
        {
            return $"{c.name}, {region}";
        }

        return c.name!;
    })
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
    // ✅ Получить все аватары текущего пользователя
    [HttpGet("avatars")]
    public async Task<IActionResult> GetAvatars()
    {
        var user = await GetCurrentUserAsync();

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => a.UserId == user.Id)
            .OrderByDescending(a => a.IsPrimary)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt })
            .ToListAsync();

        return Ok(new
        {
            primaryAvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg",
            avatars
        });
    }

    // ✅ Загрузка одного или нескольких аватаров
    [HttpPost("avatars")]
    [RequestSizeLimit(25 * 1024 * 1024)]
    public async Task<IActionResult> UploadAvatars(
    [FromForm] IFormFileCollection files,
    [FromQuery] bool makePrimary = false)
    {
        if (files == null || files.Count == 0)
            return BadRequest("Файлы обязательны");

        var allowed = new HashSet<string> { ".jpg", ".jpeg", ".png", ".gif", ".webp" };

        var user = await GetCurrentUserAsync();

        var existingCount = await _db.UserAvatars.CountAsync(a => a.UserId == user.Id);
        if (existingCount + files.Count > 10)
            return BadRequest("Максимум 10 аватаров");

        var avatarsPath = Path.Combine(_env.WebRootPath, "avatars", user.Id);
        Directory.CreateDirectory(avatarsPath);

        var createdEntities = new List<UserAvatar>();

        foreach (var file in files)
        {
            if (file == null || file.Length == 0) continue;
            if (file.Length > 5 * 1024 * 1024) return BadRequest("Каждый файл максимум 5 МБ");

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowed.Contains(ext)) return BadRequest("Только изображения");

            var fileName = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(avatarsPath, fileName);

            using (var stream = new FileStream(fullPath, FileMode.Create))
                await file.CopyToAsync(stream);

            var url = $"/avatars/{user.Id}/{fileName}";

            var avatar = new UserAvatar
            {
                UserId = user.Id,
                Url = url,
                IsPrimary = false
            };

            _db.UserAvatars.Add(avatar);
            createdEntities.Add(avatar);
        }

        await _db.SaveChangesAsync(); // здесь появятся Id

        // ✅ Если makePrimary=true — сделаем главным последний загруженный в этом запросе
        if (makePrimary && createdEntities.Count > 0)
        {
            var primaryId = createdEntities.Last().Id;

            var all = await _db.UserAvatars
                .Where(a => a.UserId == user.Id)
                .ToListAsync();

            foreach (var a in all)
                a.IsPrimary = (a.Id == primaryId);

            var primary = all.First(a => a.Id == primaryId);

            user.AvatarUrl = primary.Url;
            var updateResult = await _userManager.UpdateAsync(user);
            if(!updateResult.Succeeded)
            {
                 return BadRequest(updateResult.Errors);
            }
        }

        return Ok(new
        {
            message = "Аватары загружены",
            avatarUrl = user.AvatarUrl, // главный (если makePrimary=true — обновится)
            uploaded = createdEntities.Select(a => new { a.Id, a.Url }).ToList()
        });
    }

    [HttpGet("{userId}/avatars")]
    public async Task<IActionResult> GetUserAvatars(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            return BadRequest("userId обязателен");

        var currentUser = await GetCurrentUserAsync();

        // Проверяем, что пользователь существует
        var targetUser = await _db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (targetUser == null)
            return NotFound("Пользователь не найден");

        if (await IsBlockedAsync(currentUser.Id, targetUser.Id))
            return NotFound("Пользователь не найден");

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsPrimary)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt })
            .ToListAsync();

        return Ok(new
        {
            userId = targetUser.Id,
            primaryAvatarUrl = targetUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
            avatars
        });
    }


    // ✅ Сделать аватар главным
    [HttpPut("avatars/{avatarId:int}/primary")]
    public async Task<IActionResult> SetPrimaryAvatar(int avatarId)
    {
        var user = await GetCurrentUserAsync();

        var avatar = await _db.UserAvatars
            .FirstOrDefaultAsync(a => a.Id == avatarId && a.UserId == user.Id);

        if (avatar == null) return NotFound("Аватар не найден");

        var all = await _db.UserAvatars.Where(a => a.UserId == user.Id).ToListAsync();
        foreach (var a in all) a.IsPrimary = (a.Id == avatarId);

        user.AvatarUrl = avatar.Url;
        var res = await _userManager.UpdateAsync(user);
        if (!res.Succeeded) return BadRequest(res.Errors);
        // await _db.SaveChangesAsync(); // Removed redundant save

        return Ok(new { message = "Главный аватар обновлён", avatarUrl = user.AvatarUrl });
    }

    // ✅ Удалить ТЕКУЩИЙ (главный) аватар
    [HttpDelete("avatar")]
    public async Task<IActionResult> DeleteCurrentAvatar()
    {
        var user = await GetCurrentUserAsync();

        // Ищем главный аватар
        var avatar = await _db.UserAvatars
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.IsPrimary);

        // Если главного нет, ищем по URL (на случай рассинхрона)
        if (avatar == null && !string.IsNullOrEmpty(user.AvatarUrl) && !user.AvatarUrl.Contains("default-avatar"))
        {
             avatar = await _db.UserAvatars
                .FirstOrDefaultAsync(a => a.UserId == user.Id && a.Url == user.AvatarUrl);
        }

        if (avatar == null)
        {
            // Если ничего не нашли, просто сбрасываем ссылку на дефолтную
            if (user.AvatarUrl != "/avatars/default-avatar.jpg")
            {
                user.AvatarUrl = "/avatars/default-avatar.jpg";
                await _userManager.UpdateAsync(user);
            }
            return Ok(new { message = "Фото профиля удалено (сброшено)" });
        }

        // Логика удаления
        try 
        {
            var relative = avatar.Url.TrimStart('/').Replace("/", Path.DirectorySeparatorChar.ToString());
            var fullPath = Path.Combine(_env.WebRootPath, relative);
            if (System.IO.File.Exists(fullPath))
                System.IO.File.Delete(fullPath);
        } 
        catch { /* игнорируем ошибки удаления файла */ }

        _db.UserAvatars.Remove(avatar);
        await _db.SaveChangesAsync();

        // Назначаем новый аватар
        var newPrimary = await _db.UserAvatars
            .Where(a => a.UserId == user.Id)
            .OrderByDescending(a => a.CreatedAt)
            .FirstOrDefaultAsync();

        if (newPrimary != null)
        {
            newPrimary.IsPrimary = true;
            user.AvatarUrl = newPrimary.Url;
        }
        else
        {
            user.AvatarUrl = "/avatars/default-avatar.jpg";
        }

        await _userManager.UpdateAsync(user);
        // await _db.SaveChangesAsync(); 

        return Ok(new { message = "Фото профиля удалено", avatarUrl = user.AvatarUrl });
    }

    // ✅ Удалить аватар
    [HttpDelete("avatars/{avatarId:int}")]
    public async Task<IActionResult> DeleteAvatar(int avatarId)
    {
        var user = await GetCurrentUserAsync();

        var avatar = await _db.UserAvatars
            .FirstOrDefaultAsync(a => a.Id == avatarId && a.UserId == user.Id);

        if (avatar == null) return NotFound("Аватар не найден");

        var wasPrimary = avatar.IsPrimary;

        // удаляем файл с диска
        var relative = avatar.Url.TrimStart('/').Replace("/", Path.DirectorySeparatorChar.ToString());
        var fullPath = Path.Combine(_env.WebRootPath, relative);
        if (System.IO.File.Exists(fullPath))
            System.IO.File.Delete(fullPath);

        _db.UserAvatars.Remove(avatar);
        await _db.SaveChangesAsync();

        // если удалили primary — назначаем новый primary или default
        if (wasPrimary)
        {
            var newPrimary = await _db.UserAvatars
                .Where(a => a.UserId == user.Id)
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();

            if (newPrimary != null)
            {
                newPrimary.IsPrimary = true;
                user.AvatarUrl = newPrimary.Url;
            }
            else
            {
                user.AvatarUrl = "/avatars/default-avatar.jpg";
            }

            await _userManager.UpdateAsync(user);
            // await _db.SaveChangesAsync();
        }

        return Ok(new { message = "Аватар удалён" });
    }

    private static string NormalizeNicknameOrThrow(string? raw)
    {
        var nickname = raw?.Trim();

        if (string.IsNullOrWhiteSpace(nickname))
            throw new ArgumentException("Никнейм обязателен");

        if (!nickname.StartsWith("@"))
             nickname = "@" + nickname;

        if (nickname.Length < 2)
            throw new ArgumentException("Никнейм должен содержать символы после @");

        return nickname;
    }

    // 6️⃣ Вспомогательный метод для получения текущего пользователя
    private Task<bool> IsBlockedAsync(string userId, string otherUserId)
        => _db.UserBlocks
            .AsNoTracking()
            .AnyAsync(b =>
                (b.BlockerId == userId && b.BlockedId == otherUserId) ||
                (b.BlockerId == otherUserId && b.BlockedId == userId));

    private async Task<ApplicationUser> GetCurrentUserAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) throw new UnauthorizedAccessException("User not found");
        return user;
    }
}

// DTO для обновления профиля
public class UpdateProfileDto
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    [System.ComponentModel.DataAnnotations.RegularExpression(@"^[a-zA-Z0-9_.-]+$", ErrorMessage = "Nickname can only contain English letters, numbers, underscores, dots and hyphens.")]
    public string? Nickname { get; set; }
    public string? Bio { get; set; }
    public DateOnly? BirthDate { get; set; }
    public string? JobTitle { get; set; }
    public string? City { get; set; }
    public string? PhoneNumber { get; set; }
}
