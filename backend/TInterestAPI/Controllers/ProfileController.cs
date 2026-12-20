using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.IO;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using System.Text.RegularExpressions;
using TInterestAPI.Data;
using TInterestAPI.Models;
using TInterestAPI.Services;
using Microsoft.AspNetCore.RateLimiting;
using TInterestAPI.Filters;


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
    private readonly ILogger<ProfileController> _logger;
    private const long MaxAvatarBytes = 100 * 1024 * 1024;
    private const long MaxTotalAvatarBytes = 200 * 1024 * 1024;
    private const int MaxAvatarDimension = 8192;
    private static readonly HashSet<string> AllowedAvatarExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".gif",
        ".webp"
    };
    private static readonly HashSet<string> AllowedAvatarContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/gif",
        "image/webp"
    };

    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IAvatarImageProcessingQueue _imageProcessingQueue;

    public ProfileController(
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment env,
        AppDbContext db,
        IHttpClientFactory httpClientFactory,
        ILogger<ProfileController> logger,
        IAvatarImageProcessingQueue imageProcessingQueue)
    {
        _userManager = userManager;
        _env = env;
        _db = db;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _imageProcessingQueue = imageProcessingQueue;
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

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderByDescending(a => a.IsPrimary)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt, a.FocalPointX, a.FocalPointY })
            .ToListAsync();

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
            PhotosCount = avatars.Count,
            Photos = avatars.Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt, a.FocalPointX, a.FocalPointY }).ToArray(),
            user.RegisteredAt,
            user.IsOnboardingCompleted,
            IsOnline = (DateTime.UtcNow - user.LastSeenAt).TotalMinutes < 2,
            user.LastSeenAt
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
                AvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg",
                IsOnline = (DateTime.UtcNow - user.LastSeenAt).TotalMinutes < 2,
                user.LastSeenAt
            });
        }

        // ✅ FriendsCount
        var friendsCount = await _db.Friendships
            .CountAsync(f => f.UserId1 == user.Id || f.UserId2 == user.Id);

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => a.UserId == user.Id)
            .OrderByDescending(a => a.IsPrimary)
            .ThenByDescending(a => a.CreatedAt)
            .Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt, a.FocalPointX, a.FocalPointY })
            .ToListAsync();

        // ✅ Mutual friends count
        var mutualFriendsCount = await _db.Friendships
            .AsNoTracking()
            .Where(f => f.UserId1 == currentUser.Id || f.UserId2 == currentUser.Id)
            .Select(f => f.UserId1 == currentUser.Id ? f.UserId2 : f.UserId1)
            .Join(
                _db.Friendships
                    .AsNoTracking()
                    .Where(f => f.UserId1 == user.Id || f.UserId2 == user.Id)
                    .Select(f => f.UserId1 == user.Id ? f.UserId2 : f.UserId1),
                friendId => friendId,
                friendId => friendId,
                (friendId, _) => friendId)
            .Distinct()
            .CountAsync();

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

        return Ok(new
        {
            user.FirstName,
            user.LastName,
            user.Nickname,
            user.Bio,
            user.City,
            user.JobTitle,
            Age = age,
            AvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg",
            FriendsCount = friendsCount,
            MutualFriendsCount = mutualFriendsCount,
            PhotosCount = avatars.Count,
            Photos = avatars.Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt, a.FocalPointX, a.FocalPointY }).ToArray(),
            Onboarding = onboarding,
            IsOnline = (DateTime.UtcNow - user.LastSeenAt).TotalMinutes < 2,
            user.LastSeenAt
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

            if (calculatedAge < 14)
                return BadRequest("Возраст должен быть не менее 14 лет.");
            if (calculatedAge > 150)
                return BadRequest("Возраст не может быть больше 150 лет.");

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
            .Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt, a.FocalPointX, a.FocalPointY })
            .ToListAsync();

        return Ok(new
        {
            primaryAvatarUrl = user.AvatarUrl ?? "/avatars/default-avatar.jpg",
            avatars
        });
    }

    // ✅ Загрузка одного или нескольких аватаров
    [HttpPost("avatars")]
    [EnableRateLimiting(RateLimitingConfiguration.UploadPolicy)]
    [ServiceFilter(typeof(UploadMetricsActionFilter))]
    [ServiceFilter(typeof(AvatarRequestSizeLimitFilter))]
    public async Task<IActionResult> UploadAvatars(
    [FromForm] IFormFileCollection files,
    [FromQuery] bool makePrimary = false)
    {
        if (files == null || files.Count == 0)
            return BadRequest("Файлы обязательны");
        if (files.Count > 10)
            return BadRequest("За один запрос можно загрузить не более 10 файлов");
        if (files.Sum(file => file?.Length ?? 0) > MaxTotalAvatarBytes)
            return BadRequest("Суммарный размер файлов не должен превышать 200 МБ");

        var user = await GetCurrentUserAsync();

        var client = _httpClientFactory.CreateClient("StorageService");
        var createdEntities = new List<UserAvatar>();
        var uploadedUrls = new List<string>();

        foreach (var file in files)
        {
            if (file == null || file.Length == 0) continue;

            if (!TryValidateAvatarUpload(file, out var error))
            {
                await CleanupUploadedFilesAsync(client, uploadedUrls, user.Id);
                return BadRequest(error);
            }

            var fileName = $"{Guid.NewGuid():N}.webp"; // Всегда сохраняем как WebP
            string? url = null;
            string? inputTempPath = null;
            string? outputTempPath = null;

            try
            {
                var tempRoot = Path.Combine(_env.ContentRootPath, "uploads_tmp");
                Directory.CreateDirectory(tempRoot);
                inputTempPath = Path.Combine(tempRoot, $"{Guid.NewGuid():N}.upload");
                await using (var input = System.IO.File.Create(inputTempPath))
                await using (var source = file.OpenReadStream())
                {
                    await source.CopyToAsync(input, HttpContext.RequestAborted);
                }

                var isWebp = file.ContentType == "image/webp" ||
                             file.FileName.EndsWith(".webp", StringComparison.OrdinalIgnoreCase);
                outputTempPath = isWebp
                    ? inputTempPath
                    : Path.Combine(tempRoot, $"{Guid.NewGuid():N}.webp");

                var processingResult = await _imageProcessingQueue.EnqueueAsync(
                    inputTempPath,
                    outputTempPath,
                    isWebp,
                    MaxAvatarDimension,
                    HttpContext.RequestAborted);
                if (processingResult.IsBusy)
                    return StatusCode(StatusCodes.Status429TooManyRequests, processingResult.Error);
                if (!processingResult.Succeeded)
                {
                    await CleanupUploadedFilesAsync(client, uploadedUrls, user.Id);
                    return BadRequest(processingResult.Error ?? "Не удалось обработать изображение");
                }

                using var content = new MultipartFormDataContent();
                await using var output = System.IO.File.OpenRead(outputTempPath);
                using var streamContent = new StreamContent(output);
                content.Add(streamContent, "file", fileName);

                var uploadUrl = $"/api/storage/upload?folder=avatars&subfolder={user.Id}&preserveFileName=true";
                uploadedUrls.Add($"/avatars/{user.Id}/{fileName}");
                using var uploadRequest = new HttpRequestMessage(HttpMethod.Post, uploadUrl)
                {
                    Content = content
                };
                uploadRequest.Headers.Add("X-Storage-Owner-Id", user.Id);
                var response = await client.SendAsync(uploadRequest, HttpContext.RequestAborted);
                response.EnsureSuccessStatusCode();

                if (response.IsSuccessStatusCode)
                {
                    var result = await response.Content.ReadFromJsonAsync<StorageUploadResponse>();
                    if (result != null && !string.IsNullOrWhiteSpace(result.Url))
                    {
                        url = result.Url;
                    }
                }
            }
            catch (Exception ex)
            {
                await CleanupUploadedFilesAsync(client, uploadedUrls, user.Id);
                _logger.LogWarning(ex, "Failed to upload avatar to StorageService.");
                return Problem("Не удалось загрузить файл в микросервис хранения.");
            }
            finally
            {
                if (!string.IsNullOrWhiteSpace(outputTempPath) &&
                    !string.Equals(outputTempPath, inputTempPath, StringComparison.OrdinalIgnoreCase))
                    DeleteTemporaryUpload(outputTempPath);
                DeleteTemporaryUpload(inputTempPath);
            }

            if (string.IsNullOrWhiteSpace(url))
            {
                await CleanupUploadedFilesAsync(client, uploadedUrls, user.Id);
                return BadRequest("Не удалось загрузить файл в микросервис хранилища.");
            }

            var avatar = new UserAvatar
            {
                UserId = user.Id,
                Url = url,
                IsPrimary = false
            };

            _db.UserAvatars.Add(avatar);
            createdEntities.Add(avatar);
        }

        Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction? transaction = null;
        try
        {
            transaction = await _db.Database.BeginTransactionAsync();
            await _db.SaveChangesAsync(); // здесь появятся Id
            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            var databaseRollbackConfirmed = transaction is null;
            if (transaction is not null)
            {
                try
                {
                    await transaction.RollbackAsync();
                    databaseRollbackConfirmed = true;
                }
                catch (Exception rollbackException)
                {
                    _logger.LogWarning(
                        rollbackException,
                        "Could not confirm avatar metadata rollback; retaining uploaded files.");
                }
            }

            if (databaseRollbackConfirmed)
            await CleanupUploadedFilesAsync(client, uploadedUrls, user.Id);

            _logger.LogError(ex, "Failed to save avatar metadata after Storage upload.");
            return Problem("Не удалось сохранить данные аватаров.");
        }
        finally
        {
            if (transaction is not null)
                await transaction.DisposeAsync();
        }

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
            await _userManager.UpdateAsync(user);
            await _db.SaveChangesAsync();
        }

        return Ok(new
        {
            message = "Аватары загружены",
            avatarUrl = user.AvatarUrl, // главный (если makePrimary=true — обновится)
            uploaded = createdEntities.Select(a => new { a.Id, a.Url, a.IsPrimary, a.FocalPointX, a.FocalPointY }).ToList()
        });
    }

    private static async Task CleanupUploadedFilesAsync(
        HttpClient client,
        IEnumerable<string> urls,
        string ownerId)
    {
        foreach (var url in urls.Distinct(StringComparer.Ordinal))
        {
            try
            {
                using var request = new HttpRequestMessage(
                    HttpMethod.Delete,
                    $"/api/storage/delete?path={Uri.EscapeDataString(url)}");
                request.Headers.Add("X-Storage-Owner-Id", ownerId);
                using var response = await client.SendAsync(request);
                _ = response.IsSuccessStatusCode;
            }
            catch
            {
                // Cleanup is best effort; the storage reconciler can retry later.
            }
        }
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
            .Select(a => new { a.Id, a.Url, a.IsPrimary, a.CreatedAt, a.FocalPointX, a.FocalPointY })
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
        await _userManager.UpdateAsync(user);
        await _db.SaveChangesAsync();

        return Ok(new { message = "Главный аватар обновлён", avatarUrl = user.AvatarUrl });
    }

    [HttpPut("avatars/{avatarId:int}/focus")]
    public async Task<IActionResult> SetAvatarFocus(int avatarId, [FromBody] SetAvatarFocusDto dto)
    {
        if (dto == null)
            return BadRequest("Точка фокуса обязательна");

        var user = await GetCurrentUserAsync();

        var avatar = await _db.UserAvatars
            .FirstOrDefaultAsync(a => a.Id == avatarId && a.UserId == user.Id);

        if (avatar == null) return NotFound("Аватар не найден");

        avatar.FocalPointX = Clamp01(dto.X);
        avatar.FocalPointY = Clamp01(dto.Y);

        await _db.SaveChangesAsync();

        return Ok(new
        {
            message = "Точка фокуса сохранена",
            avatarId = avatar.Id,
            avatar.Url,
            avatar.FocalPointX,
            avatar.FocalPointY
        });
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

        // удаляем файл через StorageService (если доступен), либо с диска
        var client = _httpClientFactory.CreateClient("StorageService");
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Delete,
                $"/api/storage/delete?path={Uri.EscapeDataString(avatar.Url)}");
            request.Headers.Add("X-Storage-Owner-Id", user.Id);
            using var response = await client.SendAsync(request, HttpContext.RequestAborted);
            response.EnsureSuccessStatusCode();
        }
        catch { /* best effort */ }

        var relative = avatar.Url.TrimStart('/').Replace("/", Path.DirectorySeparatorChar.ToString());
        var rootPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, "avatars"));
        var fullPath = Path.GetFullPath(Path.Combine(_env.WebRootPath, relative));
        if (fullPath.StartsWith(rootPath, StringComparison.OrdinalIgnoreCase) &&
            System.IO.File.Exists(fullPath))
        {
            System.IO.File.Delete(fullPath);
        }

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
            await _db.SaveChangesAsync();
        }

        return Ok(new { message = "Аватар удалён" });
    }

    private static string NormalizeNicknameOrThrow(string? raw)
    {
        var nickname = raw?.Trim();

        if (string.IsNullOrWhiteSpace(nickname))
            throw new ArgumentException("Никнейм обязателен");

        nickname = $"@{nickname.TrimStart('@')}";

        if (nickname.Length < 2)
            throw new ArgumentException("Никнейм должен содержать символы после @");

        if (!Regex.IsMatch(nickname, "^@[A-Za-z0-9_.-]+$"))
            throw new ArgumentException("Никнейм может содержать только латиницу, цифры и символы _.-");

        return nickname;
    }

    private static double Clamp01(double value) => Math.Clamp(value, 0d, 1d);

    private static bool TryValidateAvatarUpload(IFormFile? file, out string error)
    {
        if (file == null || file.Length == 0)
        {
            error = "Файл обязателен";
            return false;
        }

        if (file.Length > MaxAvatarBytes)
        {
            error = "Каждый файл максимум 100 МБ";
            return false;
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedAvatarExtensions.Contains(extension))
        {
            error = "Только изображения";
            return false;
        }

        if (string.IsNullOrWhiteSpace(file.ContentType) || !AllowedAvatarContentTypes.Contains(file.ContentType))
        {
            error = "Только изображения";
            return false;
        }

        if (!HasValidImageSignature(file, extension))
        {
            error = "Недопустимый файл изображения";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private void DeleteTemporaryUpload(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return;

        try
        {
            System.IO.File.Delete(path);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to remove temporary avatar upload.");
        }
    }

    private static bool HasValidImageSignature(IFormFile file, string extension)
    {
        Span<byte> header = stackalloc byte[12];
        using var stream = file.OpenReadStream();
        var read = stream.Read(header);
        if (read < header.Length)
        {
            return false;
        }

        if (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0xFF && header[1] == 0xD8;
        }

        if (extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0x89 &&
                   header[1] == 0x50 &&
                   header[2] == 0x4E &&
                   header[3] == 0x47 &&
                   header[4] == 0x0D &&
                   header[5] == 0x0A &&
                   header[6] == 0x1A &&
                   header[7] == 0x0A;
        }

        if (extension.Equals(".gif", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0x47 &&
                   header[1] == 0x49 &&
                   header[2] == 0x46 &&
                   header[3] == 0x38 &&
                   (header[4] == 0x37 || header[4] == 0x39) &&
                   header[5] == 0x61;
        }

        if (extension.Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0x52 &&
                   header[1] == 0x49 &&
                   header[2] == 0x46 &&
                   header[3] == 0x46 &&
                   header[8] == 0x57 &&
                   header[9] == 0x45 &&
                   header[10] == 0x42 &&
                   header[11] == 0x50;
        }

        return false;
    }

    // 6️⃣ Вспомогательный метод для получения текущего пользователя
    private Task<bool> IsBlockedAsync(string userId, string otherUserId)
        => _db.UserBlocks
            .AsNoTracking()
            .AnyAsync(b =>
                (b.BlockerId == userId && b.BlockedId == otherUserId) ||
                (b.BlockerId == otherUserId && b.BlockedId == userId));

    private async Task<ApplicationUser> GetCurrentUserAsync()
        => await _userManager.GetUserAsync(User)
           ?? throw new UnauthorizedAccessException("Пользователь не найден");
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

public class SetAvatarFocusDto
{
    public double X { get; set; }
    public double Y { get; set; }
}

public class StorageUploadResponse
{
    public string? Url { get; set; }
    public string? FileName { get; set; }
}
