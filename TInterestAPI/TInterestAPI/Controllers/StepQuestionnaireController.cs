using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TInterestAPI.Data;
using TInterestAPI.Models;
using Microsoft.EntityFrameworkCore;

[Authorize]
[Route("api/step-questionnaire")]
[ApiController]
public class StepQuestionnaireController : ControllerBase
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public StepQuestionnaireController(AppDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    // Получить текущий вопрос (следующий неотвеченный)
    [HttpGet("current")]
    public async Task<ActionResult> GetCurrentQuestion()
    {
        var user = await _userManager.GetUserAsync(User);

        var answeredQuestionIds = await _context.UserAnswers
            .Where(ua => ua.UserId == user.Id)
            .Select(ua => ua.QuestionId)
            .ToListAsync();

        var nextQuestion = await _context.Questions
            .Include(q => q.Options)
            .Where(q => !answeredQuestionIds.Contains(q.Id))
            .OrderBy(q => q.Id)
            .Select(q => new
            {
                q.Id,
                q.Text,
                q.Type,
                Options = q.Options.Select(o => new { o.Id, o.Text })
            })
            .FirstOrDefaultAsync();

        if (nextQuestion == null)
            return Ok(new { finished = true, message = "Анкета завершена!" });

        return Ok(new { finished = false, question = nextQuestion });
    }

    // Сохранить ответ и получить следующий вопрос
    [HttpPost("answer")]
    public async Task<ActionResult> SaveAnswer(AnswerDto dto)
    {
        var user = await _userManager.GetUserAsync(User);

        // Удаляем старый ответ (если был)
        var existing = await _context.UserAnswers
            .FirstOrDefaultAsync(ua => ua.UserId == user.Id && ua.QuestionId == dto.QuestionId);

        if (existing != null)
            _context.UserAnswers.Remove(existing);

        // Сохраняем новый
        var answer = new UserAnswer
        {
            UserId = user.Id,
            QuestionId = dto.QuestionId,
            SelectedOptionId = dto.SelectedOptionId,
            TextAnswer = dto.TextAnswer
        };

        _context.UserAnswers.Add(answer);
        await _context.SaveChangesAsync();

        // Возвращаем следующий вопрос
        return await GetCurrentQuestion();
    }
}

public class AnswerDto
{
    public int QuestionId { get; set; }
    public int? SelectedOptionId { get; set; }
    public string? TextAnswer { get; set; }
}