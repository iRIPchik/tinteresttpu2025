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
    private readonly IUserClusterService _userClusterService;

    public OnboardingController(
        UserManager<ApplicationUser> userManager,
        AppDbContext context,
        IUserClusterService userClusterService)
    {
        _userManager = userManager;
        _context = context;
        _userClusterService = userClusterService;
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

        if (!OnboardingAnswerValidator.TryNormalizeAnswersByIndex(
                payload,
                out var normalizedByIndex,
                out var validationError))
        {
            return BadRequest(validationError);
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();
        try
        {
            var userAnswers = await _context.OnboardingAnswers
                .Where(answer => answer.UserId == user.Id)
                .ToListAsync();

            var byQuestionId = userAnswers.ToDictionary(answer => answer.QuestionId);

            foreach (var (index, selectedOptionIds) in normalizedByIndex)
            {
                var questionId = OnboardingData.Questions[index - 1].Id;

                if (byQuestionId.TryGetValue(questionId, out var existing))
                {
                    existing.SelectedOptionIds = selectedOptionIds;
                    existing.AnsweredAt = DateTime.UtcNow;
                    continue;
                }

                var created = new OnboardingAnswer
                {
                    UserId = user.Id,
                    QuestionId = questionId,
                    SelectedOptionIds = selectedOptionIds,
                    AnsweredAt = DateTime.UtcNow
                };

                _context.OnboardingAnswers.Add(created);
                byQuestionId[questionId] = created;
            }

            var completed = OnboardingData.Questions
                .Select(question => question.Id)
                .All(questionId =>
                    byQuestionId.TryGetValue(questionId, out var answer) &&
                    answer.SelectedOptionIds is { Length: > 0 });

            user.IsOnboardingCompleted = completed;
            await _context.SaveChangesAsync();

            var clusters = await _userClusterService.RecalculateAsync(user.Id);
            await transaction.CommitAsync();

            return Ok(new
            {
                message = "Ответы сохранены",
                onboardingCompleted = user.IsOnboardingCompleted,
                clusters
            });
        }
        catch
        {
            await transaction.RollbackAsync();
            throw;
        }

    }

}
