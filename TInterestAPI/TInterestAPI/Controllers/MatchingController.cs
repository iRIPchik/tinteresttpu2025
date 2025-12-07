using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;
using TInterestAPI.Services;

//
// Контроллер для работы с алгоритмом матчинга пользователей (аналог Tinder)
// 
[Route("api/[controller]")]
[ApiController]
[Authorize]
public class MatchingController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;

    public MatchingController(UserManager<ApplicationUser> userManager, AppDbContext context)
    {
        _userManager = userManager;
        _context = context;
    }

    //
    // Получить следующую карточку пользователя для просмотра (одна карточка, как в Tinder)
    // 
    [HttpGet("next")]
    public async Task<IActionResult> GetNextMatch()
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (!currentUser.IsOnboardingCompleted)
            return BadRequest("Сначала пройдите анкету");

        var candidates = await GetPotentialMatches(currentUser);
        var best = candidates.FirstOrDefault();

        return best == null
            ? NotFound("Подходящих людей пока нет")
            : Ok(best);
    }

    //
    // Получить потенциальные совпадения для текущего пользователя
    // 
    private async Task<List<object>> GetPotentialMatches(ApplicationUser currentUser, int? limit = null)
    {
        var allAnswers = await _context.OnboardingAnswers
            .Where(a => a.UserId != currentUser.Id)
            .ToListAsync();

        var otherUsers = allAnswers
            .GroupBy(a => a.UserId)
            .Select(g => new { UserId = g.Key, Answers = g.ToList() })
            .ToList();

        var result = new List<(double Score, ApplicationUser User)>();

        foreach (var other in otherUsers)
        {
            var user = await _userManager.FindByIdAsync(other.UserId);
            if (user == null || !user.IsOnboardingCompleted) continue;

            var score = CalculateMatchScore(currentUser.Id, user.Id);
            if (score >= OnboardingData.MatchThreshold)
                result.Add((score, user));
        }

        return result
            .OrderByDescending(x => x.Score)
            .Take(limit ?? int.MaxValue)
            .Select(x => new
            {
                x.User.Id,
                x.User.FirstName,
                x.User.Nickname,
                x.User.Bio,
                AvatarUrl = x.User.AvatarUrl ?? "/avatars/default-avatar.jpg",
                MatchPercentage = Math.Round(x.Score * 100, 1),
                x.User.RegisteredAt
            })
            .Cast<object>()
            .ToList();
    }

    //
    // Рассчитать score совпадения двух пользователей на основе ответов анкеты
    // 
    private double CalculateMatchScore(string userId1, string userId2)
    {
        // Загружаем ответы пользователей из базы и превращаем в словари
        var answers1 = _context.OnboardingAnswers
            .Where(a => a.UserId == userId1)
            .ToDictionary(a => a.QuestionId, a => a.SelectedOptionIds);

        var answers2 = _context.OnboardingAnswers
            .Where(a => a.UserId == userId2)
            .ToDictionary(a => a.QuestionId, a => a.SelectedOptionIds);

        double numerator = 0;  // Σ wᵢ × Mᵢ

        // Цикл по всем 7 вопросам анкеты
        for (int q = 1; q <= 7; q++)
        {
            if (!answers1.ContainsKey(q) || !answers2.ContainsKey(q)) continue;

            var set1 = answers1[q];
            var set2 = answers2[q];

            // Определяем ID "Другое" для каждого вопроса
            var otherId = q switch
            {
                1 => 108,
                2 => 206,
                3 => 306,
                4 => 407,
                5 => 505,
                6 => 606,
                7 => 708,
                _ => 0
            };

            bool hasOther1 = set1.Contains(otherId);
            bool hasOther2 = set2.Contains(otherId);

            double m; // Оценка совпадения Mᵢ

            if (hasOther1 && hasOther2)
                m = 0.25;   // оба выбрали "Другое"
            else if (hasOther1 || hasOther2)
                m = 0.2;    // один выбрал "Другое"
            else
            {
                var intersection = set1.Intersect(set2).Count();
                var union = set1.Union(set2).Count();

                m = union == 0 ? 0.0 : (intersection / (double)union) switch
                {
                    0 => 0.0,
                    < 0.5 => 0.3,
                    0.5 => 0.5,
                    < 1.0 => 0.75,
                    1.0 => 1.0,
                    _ => 0.0
                };
            }

            numerator += m * OnboardingData.QuestionWeights[q];
        }

        return numerator / OnboardingData.TotalWeight;
    }

    //
    // Получить ленту пользователей с возможностью фильтрации по городу и ответам анкеты
    // 
    [HttpGet("feed")]
    public async Task<IActionResult> GetFeed(
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 10,
        [FromQuery] string? city = null,
        [FromQuery] string? answers = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (!currentUser.IsOnboardingCompleted)
            return BadRequest("Пройдите анкету");

        page = Math.Max(1, page);
        pageSize = Math.Min(50, Math.Max(1, pageSize));

        var query = _userManager.Users
            .Where(u => u.Id != currentUser.Id && u.IsOnboardingCompleted);

        // Фильтр по городу
        if (!string.IsNullOrWhiteSpace(city))
            query = query.Where(u => u.City != null && EF.Functions.Like(u.City, $"%{city}%"));

        // Фильтр по ответам анкеты
        Dictionary<int, List<int>>? parsedAnswers = null;
        if (!string.IsNullOrWhiteSpace(answers))
        {
            parsedAnswers = new Dictionary<int, List<int>>();
            foreach (var pair in answers.Split(';', StringSplitOptions.RemoveEmptyEntries))
            {
                var parts = pair.Split(':');
                if (parts.Length != 2) continue;
                if (!int.TryParse(parts[0], out int qId)) continue;
                var ids = parts[1].Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .Where(x => int.TryParse(x, out _))
                    .Select(int.Parse)
                    .ToList();
                if (ids.Any()) parsedAnswers[qId] = ids;
            }

            if (parsedAnswers.Any())
            {
                foreach (var kvp in parsedAnswers)
                {
                    var qId = kvp.Key;
                    var optionIds = kvp.Value;
                    query = query.Where(u => u.OnboardingAnswers
                        .Any(a => a.QuestionId == qId && optionIds.All(id => a.SelectedOptionIds.Contains(id))));
                }
            }
        }

        var users = await query
            .Include(u => u.OnboardingAnswers)
            .OrderBy(u => Guid.NewGuid())
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        var userIds = users.Select(u => u.Id).ToList();
        var likes = await _context.Likes
            .Where(l => userIds.Contains(l.FromUserId) || userIds.Contains(l.ToUserId))
            .ToListAsync();

        var result = users.Select(u => new
        {
            u.Id,
            u.Nickname,
            u.FirstName,
            u.Bio,
            u.City,
            AvatarUrl = u.AvatarUrl ?? "/avatars/default-avatar.jpg",

            // ← ответы на анкету каждого пользователя
            Answers = u.OnboardingAnswers
                .OrderBy(a => a.QuestionId)
                .Select(a => new
                {
                    QuestionId = a.QuestionId,
                    Question = OnboardingData.Questions.First(q => q.Id == a.QuestionId).Text,
                    Selected = a.SelectedOptionIds.Select(id =>
                        OnboardingData.Questions
                            .First(q => q.Id == a.QuestionId)
                            .Options.First(o => o.Id == id).Text
                    )
                }),

            isLikedByMe = likes.Any(l => l.FromUserId == currentUser.Id && l.ToUserId == u.Id),
            isMutual = likes.Any(l => l.FromUserId == currentUser.Id && l.ToUserId == u.Id) &&
                       likes.Any(l => l.FromUserId == u.Id && l.ToUserId == currentUser.Id)
        }).ToList();

        return Ok(result);
    }
}
