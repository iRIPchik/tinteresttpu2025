using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;
using TInterestAPI.Services;
using static TInterestAPI.Services.OnboardingData;

namespace TInterestAPI.Controllers;

//
// Контроллер для прохождения и управления онбордингом пользователей
// 
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class OnboardingController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public OnboardingController(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    // 1️ Проверка, нужно ли показывать онбординг
    [HttpGet("status")]
    public async Task<IActionResult> GetStatus()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return Unauthorized();

        return Ok(new { showOnboarding = !user.IsOnboardingCompleted });
    }

    //
    // DTO для отправки ответа на вопрос
    // 
    // ✅ Получить ответ на конкретный вопрос (как edit, но один)
    [HttpGet("answers/{questionId:int}")]
    public async Task<IActionResult> GetAnswerByQuestionId(int questionId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return Unauthorized();

        var question = OnboardingData.Questions.FirstOrDefault(q => q.Id == questionId);
        if (question == null)
            return BadRequest("Неверный id вопроса");

        var answer = await _context.OnboardingAnswers
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.QuestionId == questionId);

        var selectedOptionIds = answer?.SelectedOptionIds ?? Array.Empty<int>();

        var selectedOptions = question.Options
            .Where(o => selectedOptionIds.Contains(o.Id))
            .Select(o => new { o.Id, o.Text })
            .ToList();

        return Ok(new
        {
            questionId,
            question = question.Text,
            selectedOptionIds,
            selectedOptions
        });
    }


    // 5️ Получить все ответы с текстами вопросов и выбранными вариантами (для редактирования)
    // ✅ Получить вопрос по индексу (1..N)
    [HttpGet("questions/{index:int}")]
public IActionResult GetQuestionByIndex(int index)
{
    if (index < 1 || index > OnboardingData.Questions.Count)
        return BadRequest("Неверный индекс вопроса");

    var q = OnboardingData.Questions[index - 1];

    return Ok(new
    {
        index,
        totalSteps = OnboardingData.Questions.Count,
        questionId = q.Id,
        question = q.Text,
        options = q.Options.Select(o => new { o.Id, o.Text }),
        isLast = index == OnboardingData.Questions.Count
    });
}


    // ✅ Массовое обновление: index -> selectedOptionIds
    [HttpPut("answers/by-index")]
    public async Task<IActionResult> UpsertAnswersByIndex([FromBody] Dictionary<int, int[]> payload)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return Unauthorized();

        if (payload == null || payload.Count == 0)
            return BadRequest("Пустые данные");

        // 1) валидируем индексы
        foreach (var idx in payload.Keys)
        {
            if (idx < 1 || idx > OnboardingData.Questions.Count)
                return BadRequest($"Неверный индекс вопроса: {idx}");
        }

        // 2) проверяем, что есть ответы на каждый вопрос и минимум один вариант
        var normalizedByIndex = new Dictionary<int, int[]>();
        for (int idx = 1; idx <= OnboardingData.Questions.Count; idx++)
        {
            if (!payload.TryGetValue(idx, out var selectedIds))
                return BadRequest($"Вопрос {idx}: требуется ответ");

            var normalizedSelectedIds = (selectedIds ?? Array.Empty<int>())
                .Distinct()
                .ToArray();

            if (normalizedSelectedIds.Length == 0)
                return BadRequest($"Вопрос {idx}: выберите минимум один вариант");

            normalizedByIndex[idx] = normalizedSelectedIds;
        }

        // 3) подгружаем существующие ответы пользователя
        var userAnswers = await _context.OnboardingAnswers
            .Where(a => a.UserId == user.Id)
            .ToListAsync();

        var byQuestionId = userAnswers.ToDictionary(a => a.QuestionId, a => a);

        // 4) upsert
        foreach (var (index, normalizedSelectedIds) in normalizedByIndex)
        {
            var questionId = OnboardingData.Questions[index - 1].Id;

            if (!byQuestionId.TryGetValue(questionId, out var existing))
            {
                var created = new OnboardingAnswer
                {
                    UserId = user.Id,
                    QuestionId = questionId,
                    SelectedOptionIds = normalizedSelectedIds,
                    AnsweredAt = DateTime.UtcNow
                };

                _context.OnboardingAnswers.Add(created);
                byQuestionId[questionId] = created; // важно: чтобы проверка ниже учитывала новые
            }
            else
            {
                existing.SelectedOptionIds = normalizedSelectedIds;
                existing.AnsweredAt = DateTime.UtcNow;
            }
        }

        await _context.SaveChangesAsync();

        // 5) проверяем: есть ли для КАЖДОГО вопроса хотя бы один выбранный вариант
        //    (берём актуальные данные из byQuestionId; оно уже обновлено)
        var allQuestionIds = OnboardingData.Questions.Select(q => q.Id).ToList();

        var completed = allQuestionIds.All(qid =>
            byQuestionId.TryGetValue(qid, out var ans) &&
            ans.SelectedOptionIds != null &&
            ans.SelectedOptionIds.Length > 0);

        // 6) если всё заполнено - помечаем онбординг завершённым
        if (completed && !user.IsOnboardingCompleted)
        {
            user.IsOnboardingCompleted = true;
            await _userManager.UpdateAsync(user);
        }
        // 7) пересчитать кластеры при любом обновлении ответов
        var clusters = await RecalculateAndUpsertUserClustersAsync(user.Id);
        return Ok(new
        {
            message = "Ответы сохранены",
            onboardingCompleted = user.IsOnboardingCompleted,
            clusters
        });

    }
    private async Task<IReadOnlyList<UserClusterScore>> RecalculateAndUpsertUserClustersAsync(string userId)
    {
        // 1) собрать все выбранные optionIds пользователя
        var optionIds = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .SelectMany(a => a.SelectedOptionIds)
            .Distinct()
            .ToListAsync();

        // 2) посчитать кластеры (Top-5 + Top-2 primary)
        var computed = CalculateUserClusters(optionIds, topK: 5, threshold: 0.35);
        var computedIds = computed.Select(x => x.ClusterId).Distinct().ToArray();

        var existing = await _context.Clusters
            .AsNoTracking()
            .Where(c => computedIds.Contains(c.Id))
            .Select(c => c.Id)
            .ToListAsync();

        var missing = computedIds.Except(existing).ToList();

        if (missing.Count > 0)
            throw new InvalidOperationException($"Clusters справочник не заполнен. Не найдены ClusterId: {string.Join(",", missing)}");

        // 4) удалить старые user clusters (EF Core 7+)
        await _context.UserClusters
            .Where(x => x.UserId == userId)
            .ExecuteDeleteAsync();

        // 5) вставить новые
        var now = DateTime.UtcNow;

        var rows = computed.Select(x => new UserCluster
        {
            UserId = userId,
            ClusterId = x.ClusterId,
            Score = (float)x.Score,
            IsPrimary = x.IsPrimary,
            UpdatedAt = now
        }).ToList();

        _context.UserClusters.AddRange(rows);

        await _context.SaveChangesAsync();
        return computed;
    }

}
