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

    // 2️ Получить текущий вопрос онбординга
    [HttpGet("question")]
    public async Task<IActionResult> GetCurrentQuestion()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user.IsOnboardingCompleted)
            return Ok(new { completed = true });

        var answeredCount = await _context.OnboardingAnswers
            .CountAsync(a => a.UserId == user.Id);

        // Если ответы заполнены — помечаем онбординг завершённым
        if (answeredCount >= OnboardingData.Questions.Count)
        {
            user.IsOnboardingCompleted = true;
            await _userManager.UpdateAsync(user);
            return Ok(new { completed = true, message = "Добро пожаловать в TInterest!" });
        }

        var question = OnboardingData.Questions[answeredCount];

        return Ok(new
        {
            currentStep = answeredCount + 1,
            totalSteps = OnboardingData.Questions.Count,
            question = question.Text,
            options = question.Options.Select(o => new { o.Id, o.Text }),
            isLast = answeredCount == OnboardingData.Questions.Count - 1
        });
    }

    // 3️ Отправка ответа на текущий вопрос
    [HttpPost("answer")]
    public async Task<IActionResult> SubmitAnswer([FromBody] SubmitAnswerDto dto)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user.IsOnboardingCompleted)
            return BadRequest("Онбординг уже завершён");

        var answeredCount = await _context.OnboardingAnswers.CountAsync(a => a.UserId == user.Id);
        var currentQuestionId = answeredCount + 1;

        if (currentQuestionId > OnboardingData.Questions.Count)
            return BadRequest("Все вопросы уже отвечены");

        var answer = new OnboardingAnswer
        {
            UserId = user.Id,
            QuestionId = currentQuestionId,
            SelectedOptionIds = dto.SelectedOptionIds ?? new List<int>()
        };

        _context.OnboardingAnswers.Add(answer);
        await _context.SaveChangesAsync();

        // Если это последний вопрос — помечаем онбординг завершённым
        if (currentQuestionId == OnboardingData.Questions.Count)
        {
            user.IsOnboardingCompleted = true;
            await _userManager.UpdateAsync(user);
        }

        return Ok(new { next = true });
    }

    //
    // DTO для отправки ответа на вопрос
    // 
    public class SubmitAnswerDto
    {
        public List<int> SelectedOptionIds { get; set; } = new();
    }

    // 4️ Вернуться к предыдущему вопросу
    [HttpPost("back")]
    public async Task<IActionResult> GoBack()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user.IsOnboardingCompleted) return BadRequest("Онбординг завершён");

        var answers = await _context.OnboardingAnswers
            .Where(a => a.UserId == user.Id)
            .OrderByDescending(a => a.QuestionId)
            .ToListAsync();

        if (answers.Any())
        {
            var lastAnswer = answers.First();
            _context.OnboardingAnswers.Remove(lastAnswer);
            await _context.SaveChangesAsync();
        }

        return Ok(new { message = "Вернулись к предыдущему вопросу" });
    }

    // 5️ Получить все ответы с текстами вопросов и выбранными вариантами (для редактирования)
    [HttpGet("answers/edit")]
    public async Task<IActionResult> GetAnswersForEdit()
    {
        var user = await _userManager.GetUserAsync(User);

        var answers = await _context.OnboardingAnswers
            .Where(a => a.UserId == user.Id)
            .OrderBy(a => a.QuestionId)
            .ToListAsync();

        var result = new List<object>();

        foreach (var answer in answers)
        {
            var question = OnboardingData.Questions.FirstOrDefault(q => q.Id == answer.QuestionId);
            if (question == null) continue;

            var selectedOptions = question.Options
                .Where(o => answer.SelectedOptionIds.Contains(o.Id))
                .Select(o => new { o.Id, o.Text })
                .ToList();

            result.Add(new
            {
                questionId = answer.QuestionId,
                question = question.Text,
                selectedOptionIds = answer.SelectedOptionIds,
                selectedOptions
            });
        }

        return Ok(result);
    }

    // 6️ Обновить ответ на конкретный вопрос (даже после завершения онбординга)
    [HttpPut("answers/{questionId}")]
    public async Task<IActionResult> UpdateAnswer(int questionId, [FromBody] List<int> selectedOptionIds)
    {
        var user = await _userManager.GetUserAsync(User);

        if (questionId < 1 || questionId > OnboardingData.Questions.Count)
            return BadRequest("Неверный номер вопроса");

        var answer = await _context.OnboardingAnswers
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.QuestionId == questionId);

        if (answer == null)
        {
            // Если ответа нет — создаём новый
            answer = new OnboardingAnswer
            {
                UserId = user.Id,
                QuestionId = questionId,
                SelectedOptionIds = selectedOptionIds
            };
            _context.OnboardingAnswers.Add(answer);
        }
        else
        {
            answer.SelectedOptionIds = selectedOptionIds;
        }

        await _context.SaveChangesAsync();
        return Ok(new { message = "Ответ сохранён" });
    }
}
