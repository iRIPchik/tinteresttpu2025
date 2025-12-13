using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;
using TInterestAPI.Services;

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

        var question = OnboardingData.Questions.FirstOrDefault(q => q.Id == questionId);
        if (question == null)
            return BadRequest("Неверный id вопроса");

        var answer = await _context.OnboardingAnswers
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.QuestionId == questionId);

        var selectedOptionIds = answer?.SelectedOptionIds ?? new List<int>();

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
    public async Task<IActionResult> UpsertAnswersByIndex([FromBody] Dictionary<int, List<int>> payload)
    {
        var user = await _userManager.GetUserAsync(User);

        if (payload == null || payload.Count == 0)
            return BadRequest("Пустые данные");

        // 1) валидируем индексы
        foreach (var idx in payload.Keys)
        {
            if (idx < 1 || idx > OnboardingData.Questions.Count)
                return BadRequest($"Неверный индекс вопроса: {idx}");
        }

        // 2) подгружаем существующие ответы пользователя
        var userAnswers = await _context.OnboardingAnswers
            .Where(a => a.UserId == user.Id)
            .ToListAsync();

        var byQuestionId = userAnswers.ToDictionary(a => a.QuestionId, a => a);

        // 3) upsert
        foreach (var (index, selectedIds) in payload)
        {
            var questionId = OnboardingData.Questions[index - 1].Id;
            var normalizedSelectedIds = selectedIds ?? new List<int>();

            if (!byQuestionId.TryGetValue(questionId, out var existing))
            {
                var created = new OnboardingAnswer
                {
                    UserId = user.Id,
                    QuestionId = questionId,
                    SelectedOptionIds = selectedIds
                };

                _context.OnboardingAnswers.Add(created);
                byQuestionId[questionId] = created; // важно: чтобы проверка ниже учитывала новые
            }
            else
            {
                existing.SelectedOptionIds = selectedIds;
            }
        }

        await _context.SaveChangesAsync();

        // 4) проверяем: есть ли для КАЖДОГО вопроса хотя бы один выбранный вариант
        //    (берём актуальные данные из byQuestionId; оно уже обновлено)
        var allQuestionIds = OnboardingData.Questions.Select(q => q.Id).ToList();

        var completed = allQuestionIds.All(qid =>
            byQuestionId.TryGetValue(qid, out var ans) &&
            ans.SelectedOptionIds != null &&
            ans.SelectedOptionIds.Count > 0);

        // 5) если всё заполнено — помечаем онбординг завершённым
        if (completed && !user.IsOnboardingCompleted)
        {
            user.IsOnboardingCompleted = true;
            await _userManager.UpdateAsync(user);
        }

        return Ok(new
        {
            message = "Ответы сохранены",
            onboardingCompleted = user.IsOnboardingCompleted
        });
    }


}
