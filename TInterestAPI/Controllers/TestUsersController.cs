// Controllers/TestUsersController.cs
using Microsoft.AspNetCore.Authorization;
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
        // ─────────────────────────────────────────────
        // 1. Базовые проверки
        // ─────────────────────────────────────────────
        if (await _userManager.FindByEmailAsync(dto.Email) != null)
            return BadRequest($"Пользователь с email {dto.Email} уже существует");

        if (await _userManager.Users.AnyAsync(u => u.Nickname == dto.Nickname))
            return BadRequest($"Никнейм {dto.Nickname} уже занят");

        // ─────────────────────────────────────────────
        // 2. Создание пользователя
        // ─────────────────────────────────────────────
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

        // ─────────────────────────────────────────────
        // 3. Обработка ответов анкеты
        // ─────────────────────────────────────────────
        var answers = dto.Answers ?? new Dictionary<int, List<int>>();

        var validOptionsByQuestion = OnboardingData.Questions
            .ToDictionary(
                q => q.Id,
                q => q.Options.Select(o => o.Id).ToHashSet()
            );

        var normalizedAnswers = new Dictionary<int, List<int>>();

        foreach (var (questionId, optionIds) in answers)
        {
            if (!validOptionsByQuestion.ContainsKey(questionId))
                return BadRequest($"Неверный QuestionId: {questionId}");

            var ids = (optionIds ?? new List<int>()).Distinct().ToList();

            // убрать "Другое"
            if (OnboardingData.OtherOptionIds.TryGetValue(questionId, out var otherId))
                ids = ids.Where(x => x != otherId).ToList();

            // валидация optionId
            var allowed = validOptionsByQuestion[questionId];
            var invalid = ids.Where(x => !allowed.Contains(x)).ToList();

            if (invalid.Count > 0)
                return BadRequest(
                    $"Вопрос {questionId}: недопустимые optionId: {string.Join(", ", invalid)}"
                );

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

        // ─────────────────────────────────────────────
        // 4. Автовычисление завершения онбординга
        // ─────────────────────────────────────────────
        var completed = OnboardingData.Questions.All(q =>
            normalizedAnswers.TryGetValue(q.Id, out var ids) &&
            ids.Count > 0
        );

        user.IsOnboardingCompleted =
            dto.IsOnboardingCompleted ?? completed;

        await _userManager.UpdateAsync(user);

        // ─────────────────────────────────────────────
        // 5. Ответ
        // ─────────────────────────────────────────────
        return Ok(new
        {
            message = "Тестовый пользователь создан",
            userId = user.Id,
            email = user.Email,
            onboardingCompleted = user.IsOnboardingCompleted
        });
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
    public Dictionary<int, List<int>>? Answers { get; set; }

    /// <summary>
    /// Позволяет вручную пометить онбординг завершённым
    /// (если null — считается автоматически)
    /// </summary>
    public bool? IsOnboardingCompleted { get; set; }
}
