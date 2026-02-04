// Controllers/TestUsersController.cs
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;
using TInterestAPI.Services;

namespace TInterestAPI.Controllers;

[Route("api/[controller]")]
[ApiController]
public class TestUsersController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public TestUsersController(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    // POST api/testusers/create
    [HttpPost("create")]
    public async Task<IActionResult> CreateTestUser([FromBody] TestUserCreateDto dto)
    {
        // 1) Базовые проверки
        if (await _userManager.FindByEmailAsync(dto.Email) != null)
            return BadRequest($"Пользователь с email {dto.Email} уже существует");

        if (await _userManager.Users.AnyAsync(u => u.Nickname == dto.Nickname))
            return BadRequest($"Никнейм {dto.Nickname} уже занят");

        // 2) Создание пользователя
        var user = new ApplicationUser
        {
            UserName = dto.Email,
            Email = dto.Email,
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            Nickname = dto.Nickname,
            Bio = dto.Bio ?? string.Empty,
            City = dto.City,
            JobTitle = dto.JobTitle,
            BirthDate = dto.BirthDate,
            EmailConfirmed = true,
            RegisteredAt = DateTime.UtcNow
        };

        var result = await _userManager.CreateAsync(user, dto.Password);
        if (!result.Succeeded)
            return BadRequest(result.Errors);

        // 3) Обработка ответов анкеты
        var answers = dto.Answers ?? new Dictionary<int, int[]>();

        var validOptionsByQuestion = OnboardingData.Questions.ToDictionary(
            q => q.Id,
            q => q.Options.Select(o => o.Id).ToHashSet()
        );

        var normalizedAnswers = new Dictionary<int, int[]>();

        foreach (var (questionId, optionIds) in answers)
        {
            if (!validOptionsByQuestion.ContainsKey(questionId))
                return BadRequest($"Неверный QuestionId: {questionId}");

            var ids = (optionIds ?? Array.Empty<int>())
                .Distinct()
                .ToArray();

            // убрать "Другое"
            if (OnboardingData.OtherOptionIds.TryGetValue(questionId, out var otherId))
                ids = ids.Where(x => x != otherId).ToArray();

            // валидация optionId
            var allowed = validOptionsByQuestion[questionId];
            var invalid = ids.Where(x => !allowed.Contains(x)).ToArray();

            if (invalid.Length > 0)
                return BadRequest($"Вопрос {questionId}: недопустимые optionId: {string.Join(", ", invalid)}");

            normalizedAnswers[questionId] = ids;

            _context.OnboardingAnswers.Add(new OnboardingAnswer
            {
                UserId = user.Id,
                QuestionId = questionId,
                SelectedOptionIds = ids,
                AnsweredAt = DateTime.UtcNow
            });
        }

        await _context.SaveChangesAsync();

        // 4) Автовычисление завершения онбординга
        var completed = OnboardingData.Questions.All(q =>
            normalizedAnswers.TryGetValue(q.Id, out var ids) &&
            ids.Length > 0
        );

        user.IsOnboardingCompleted = dto.IsOnboardingCompleted ?? completed;

        var upd = await _userManager.UpdateAsync(user);
        if (!upd.Succeeded)
            return BadRequest(upd.Errors);

        // 5) Пересчёт и сохранение кластеров при любом объёме ответов
        await RecalculateAndUpsertUserClustersAsync(user.Id);

        // 6) Для проверки — вернём кластеры
        List<object> clusters = new();

        if (user.IsOnboardingCompleted)
        {
            clusters = await _context.UserClusters.AsNoTracking()
                .Where(x => x.UserId == user.Id)
                .OrderByDescending(x => x.IsPrimary)
                .ThenByDescending(x => x.Score)
                .Select(x => (object)new { x.ClusterId, x.Score, x.IsPrimary })
                .ToListAsync();
        }

        return Ok(new
        {
            message = "Тестовый пользователь создан",
            userId = user.Id,
            email = user.Email,
            onboardingCompleted = user.IsOnboardingCompleted,
            clusters
        });
    }

    [HttpPost("fix-nicknames")]
    public async Task<IActionResult> FixAllNicknames()
    {
        var users = await _userManager.Users.ToListAsync();
        int fixedCount = 0;

        foreach (var user in users)
        {
            var oldNick = user.Nickname;
            if (string.IsNullOrWhiteSpace(oldNick)) continue;

            // Transliterate if needed
            var newNick = Transliterate(oldNick);

            // Ensure starts with @
            if (!newNick.StartsWith("@")) newNick = "@" + newNick;

            // Remove internal @
            // e.g. "@user@name" -> "@username"
            var core = newNick.Substring(1).Replace("@", "");
            newNick = "@" + core;

            // If changed
            if (newNick != oldNick)
            {
                // Uniqueness check (simple/naive for bulk fix)
                int counter = 1;
                var baseNick = newNick;
                while (users.Any(u => u.Id != user.Id && u.Nickname == newNick))
                {
                   newNick = $"{baseNick}{counter}";
                   counter++;
                }

                user.Nickname = newNick;
                await _userManager.UpdateAsync(user);
                fixedCount++;
            }
        }

        return Ok(new { message = $"Processed {users.Count} users. Fixed {fixedCount} nicknames. Debug: Translit('Привет')='{Transliterate("Привет")}'" });
    }

    private string Transliterate(string text)
    {
        if (string.IsNullOrEmpty(text)) return text;

        var result = new System.Text.StringBuilder();
        var map = new Dictionary<char, string>
        {
            {'а', "a"}, {'б', "b"}, {'в', "v"}, {'г', "g"}, {'д', "d"}, {'е', "e"}, {'ё', "yo"}, {'ж', "zh"},
            {'з', "z"}, {'и', "i"}, {'й', "y"}, {'к', "k"}, {'л', "l"}, {'м', "m"}, {'н', "n"}, {'о', "o"},
            {'п', "p"}, {'р', "r"}, {'с', "s"}, {'т', "t"}, {'у', "u"}, {'ф', "f"}, {'х', "kh"}, {'ц', "ts"},
            {'ч', "ch"}, {'ш', "sh"}, {'щ', "shch"}, {'ъ', ""}, {'ы', "y"}, {'ь', ""}, {'э', "e"}, {'ю', "yu"},
            {'я', "ya"},
            {'А', "A"}, {'Б', "B"}, {'В', "V"}, {'Г', "G"}, {'Д', "D"}, {'Е', "E"}, {'Ё', "Yo"}, {'Ж', "Zh"},
            {'З', "Z"}, {'И', "I"}, {'Й', "Y"}, {'К', "K"}, {'Л', "L"}, {'М', "M"}, {'Н', "N"}, {'О', "O"},
            {'П', "P"}, {'Р', "R"}, {'С', "S"}, {'Т', "T"}, {'У', "U"}, {'Ф', "F"}, {'Х', "Kh"}, {'Ц', "Ts"},
            {'Ч', "Ch"}, {'Ш', "Sh"}, {'Щ', "Shch"}, {'Ъ', ""}, {'Ы', "Y"}, {'Ь', ""}, {'Э', "E"}, {'Ю', "Yu"},
            {'Я', "Ya"}
        };

        foreach (var c in text)
        {
            if (map.TryGetValue(c, out var val))
            {
                result.Append(val);
            }
            else
            {
                // Only allow english letters, digits, underscore, dot, @
                if (char.IsAscii(c)) 
                    result.Append(c);
                // else skip or maybe keep if it's emoji? No, requirement is English only.
            }
        }

        return result.ToString();
    }

    private async Task RecalculateAndUpsertUserClustersAsync(string userId)
    {
        // 1) собрать все выбранные optionIds пользователя
        var optionIds = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .SelectMany(a => a.SelectedOptionIds)
            .Distinct()
            .ToListAsync();

        // 2) посчитать кластеры
        // ВАЖНО: метод должен существовать в OnboardingData
        var computed = OnboardingData.CalculateUserClusters(optionIds, topK: 5, threshold: 0.35);

        // 3) защита на случай, если справочник Clusters не засиден (FK)
        var computedIds = computed.Select(x => x.ClusterId).Distinct().ToArray();
        var existing = await _context.Clusters
            .AsNoTracking()
            .Where(c => computedIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync();

        var missing = computedIds.Except(existing).ToList();
        if (missing.Count > 0)
            throw new InvalidOperationException($"Clusters справочник не заполнен. Не найдены ClusterId: {string.Join(",", missing)}");

        // 4) удалить старые кластеры пользователя (EF Core 7+)
        await _context.UserClusters
            .Where(x => x.UserId == userId)
            .ExecuteDeleteAsync();

        // 5) вставить новые
        var now = DateTime.UtcNow;

        _context.UserClusters.AddRange(computed.Select(x => new UserCluster
        {
            UserId = userId,
            ClusterId = x.ClusterId,
            Score = (float)x.Score,
            IsPrimary = x.IsPrimary,
            UpdatedAt = now
        }));

        await _context.SaveChangesAsync();
    }
}

public class TestUserCreateDto
{
    public string Email { get; set; } = default!;
    public string Password { get; set; } = default!;

    public string FirstName { get; set; } = default!;
    public string LastName { get; set; } = default!;
    public string Nickname { get; set; } = default!;

    public string? Bio { get; set; }
    public string? City { get; set; }
    public string? JobTitle { get; set; }
    public DateOnly? BirthDate { get; set; }

    /// <summary>
    /// QuestionId → OptionIds
    /// Пример: { "1": [101,104], "5": [501] }
    /// </summary>
    public Dictionary<int, int[]>? Answers { get; set; }

    /// <summary>
    /// Позволяет вручную пометить онбординг завершённым
    /// (если null — считается автоматически)
    /// </summary>
    public bool? IsOnboardingCompleted { get; set; }
}
