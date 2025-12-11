using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using TInterestAPI.Data;
using TInterestAPI.Services;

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

    // 1. Batch — пачка карточек
    [HttpGet("batch")]
    public async Task<IActionResult> GetBatch([FromQuery] int count = 30)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (!currentUser.IsOnboardingCompleted)
            return BadRequest("Сначала пройдите анкету");

        count = Math.Clamp(count, 1, 100);
        var cutoffDate = DateTime.UtcNow.AddDays(-30);

        var viewedIds = await _context.ProfileViews
            .Where(v => v.ViewerId == currentUser.Id && v.ViewedAt >= cutoffDate)
            .Select(v => v.ViewedId)
            .ToListAsync();

        var likedIds = await _context.Likes
            .Where(l => l.FromUserId == currentUser.Id)
            .Select(l => l.ToUserId)
            .ToListAsync();

        var selectedUsers = new List<ApplicationUser>();
        int page = 0;
        int pageSize = count * 5;

        while (selectedUsers.Count < count)
        {
            var candidates = await _context.Users
                .Where(u =>
                    u.Id != currentUser.Id &&
                    u.IsOnboardingCompleted &&
                    !viewedIds.Contains(u.Id) &&
                    !likedIds.Contains(u.Id))
                .OrderBy(u => Guid.NewGuid())
                .Skip(page * pageSize)
                .Take(pageSize)
                .Include(u => u.OnboardingAnswers)
                .ToListAsync();

            if (!candidates.Any())
                break;

            // Выбираем только тех, у кого match > 50
            foreach (var u in candidates)
            {
                double score = CalculateMatchScoreCached(currentUser.Id, u.Id) * 100;
                if (score > 50)
                {
                    selectedUsers.Add(u);
                    if (selectedUsers.Count == count)
                        break;
                }
            }

            page++;
        }

        // Создаём карточки для выбранных пользователей
        var result = selectedUsers
            .Select(u => BuildProfileCard(currentUser, u, new List<Like>()))
            .OrderByDescending(c => c.MatchPercentage)
            .ToList();

        return Ok(result);
    }




    // 2. Фронтенд сообщает просмотр
    [HttpPost("viewed")]
    public async Task<IActionResult> MarkAsViewed([FromBody] ViewedDto dto)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        bool exists = await _context.ProfileViews
            .AnyAsync(v => v.ViewerId == currentUser.Id && v.ViewedId == dto.UserId);

        if (!exists)
        {
            _context.ProfileViews.Add(new ProfileView
            {
                ViewerId = currentUser.Id,
                ViewedId = dto.UserId,
                ViewedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();
        }

        return Ok();
    }

    // 3. История просмотров
    [HttpGet("history")]
    public async Task<IActionResult> GetHistory(
     [FromQuery] int offset = 0,       // смещение от последнего просмотра
     [FromQuery] int limit = 20)
    {
        var currentUser = await _userManager.GetUserAsync(User);

        limit = Math.Clamp(limit, 1, 100);
        offset = Math.Max(0, offset);

        // Сортируем по ViewedAt DESC и применяем смещение
        var query = _context.ProfileViews
            .Where(v => v.ViewerId == currentUser.Id)
            .OrderByDescending(v => v.ViewedAt)
            .Skip(offset);

        // +1 чтобы узнать, есть ли ещё
        var views = await query.Take(limit + 1).ToListAsync();

        bool hasMore = views.Count > limit;
        if (hasMore) views = views.Take(limit).ToList();

        var targetIds = views.Select(v => v.ViewedId).ToList();

        var users = await _context.Users
            .Where(u => targetIds.Contains(u.Id))
            .Include(u => u.OnboardingAnswers)
            .ToDictionaryAsync(u => u.Id);

        // грузим лайки пачкой
        var likes = await _context.Likes
            .Where(l => targetIds.Contains(l.ToUserId) || targetIds.Contains(l.FromUserId))
            .ToListAsync();

        var result = views
            .Select(v => BuildProfileCard(currentUser, users[v.ViewedId], likes))
            .ToList();

        return Ok(new
        {
            items = result,
            nextOffset = offset + views.Count,
            hasMore
        });
    }


    // ---------------------------------------------------------
    //                  ВСПОМОГАТЕЛЬНЫЕ МЕТОДЫ
    // ---------------------------------------------------------

    private dynamic BuildProfileCard(
        ApplicationUser currentUser,
        ApplicationUser targetUser,
        List<Like> likePool // <<< используем заранее загруженный список
    )
    {
        double score = CalculateMatchScoreCached(currentUser.Id, targetUser.Id);

        bool likedByMe = likePool.Any(l => l.FromUserId == currentUser.Id && l.ToUserId == targetUser.Id);
        bool likedMe = likePool.Any(l => l.FromUserId == targetUser.Id && l.ToUserId == currentUser.Id);

        var answersInfo =
            targetUser.OnboardingAnswers
                .OrderBy(a => a.QuestionId)
                .Select(a =>
                {
                    var q = OnboardingData.Questions.First(x => x.Id == a.QuestionId);
                    return new
                    {
                        a.QuestionId,
                        Question = q.Text,
                        Selected = a.SelectedOptionIds
                            .Select(id => q.Options.First(o => o.Id == id).Text)
                    };
                });

        return new
        {
            targetUser.Id,
            targetUser.FirstName,
            targetUser.Nickname,
            targetUser.Bio,
            targetUser.City,
            targetUser.JobTitle,
            AvatarUrl = targetUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
            MatchPercentage = Math.Round(score * 100, 1),
            Answers = answersInfo,
            isLikedByMe = likedByMe,
            isMutual = likedByMe && likedMe
        };
    }

    // ---------------------------------------------------------
    //          СУПЕР-ОПТИМИЗИРОВАННЫЙ MATCHING-CALC
    // ---------------------------------------------------------

    private double CalculateMatchScoreCached(string userId1, string userId2)
    {
        // загружаем оба ответа одним запросом
        var answers = _context.OnboardingAnswers
            .Where(a => a.UserId == userId1 || a.UserId == userId2)
            .AsEnumerable()
            .GroupBy(a => a.UserId)
            .ToDictionary(g => g.Key,
                g => g.ToDictionary(a => a.QuestionId, a => a.SelectedOptionIds));

        if (!answers.ContainsKey(userId1) || !answers.ContainsKey(userId2))
            return 0;

        var a1 = answers[userId1];
        var a2 = answers[userId2];

        double total = 0;

        for (int q = 1; q <= 7; q++)
        {
            if (!a1.ContainsKey(q) || !a2.ContainsKey(q)) continue;

            var set1 = a1[q];
            var set2 = a2[q];

            int otherId = OnboardingData.OtherOptionIds[q];

            bool o1 = set1.Contains(otherId);
            bool o2 = set2.Contains(otherId);

            double m;

            if (o1 && o2) m = 0.25;
            else if (o1 || o2) m = 0.2;
            else
            {
                double inter = set1.Intersect(set2).Count();
                double union = set1.Union(set2).Count();
                double similarity = union == 0 ? 0 : inter / union;

                m = similarity switch
                {
                    0 => 0,
                    < 0.5 => 0.3,
                    0.5 => 0.5,
                    < 1.0 => 0.75,
                    1.0 => 1.0,
                    _ => 0
                };
            }

            total += m * OnboardingData.QuestionWeights[q];
        }

        return total / OnboardingData.TotalWeight;
    }

    // ---------------------------------------------------------
    // Лента (feed)
    // ---------------------------------------------------------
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

        IQueryable<ApplicationUser> query = _context.Users
            .Where(u => u.Id != currentUser.Id && u.IsOnboardingCompleted);

        if (!string.IsNullOrWhiteSpace(city))
            query = query.Where(u => u.City != null && EF.Functions.Like(u.City, $"%{city}%"));

        // Фильтр ответов
        var parsed = ParseAnswersFilter(answers);
        if (parsed != null)
        {
            foreach (var kvp in parsed)
            {
                int qId = kvp.Key;
                var set = kvp.Value;

                query = query.Where(u =>
                    u.OnboardingAnswers.Any(a =>
                        a.QuestionId == qId &&
                        set.All(id => a.SelectedOptionIds.Contains(id))
                    ));
            }
        }

        var users = await query
            .OrderBy(r => EF.Functions.Random())
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Include(u => u.OnboardingAnswers)
            .ToListAsync();

        var ids = users.Select(u => u.Id).ToList();
        var likes = await _context.Likes
            .Where(l => ids.Contains(l.ToUserId) || ids.Contains(l.FromUserId))
            .ToListAsync();

        var result = users.Select(u => new
        {
            u.Id,
            u.Nickname,
            u.FirstName,
            u.Bio,
            u.City,
            AvatarUrl = u.AvatarUrl ?? "/avatars/default-avatar.jpg",

            Answers = u.OnboardingAnswers
                .OrderBy(a => a.QuestionId)
                .Select(a => new
                {
                    a.QuestionId,
                    Question = OnboardingData.Questions.First(q => q.Id == a.QuestionId).Text,
                    Selected = a.SelectedOptionIds.Select(id =>
                        OnboardingData.Questions.First(q => q.Id == a.QuestionId).Options
                            .First(o => o.Id == id).Text)
                }),

            isLikedByMe = likes.Any(l => l.FromUserId == currentUser.Id && l.ToUserId == u.Id),
            isMutual =
                likes.Any(l => l.FromUserId == currentUser.Id && l.ToUserId == u.Id) &&
                likes.Any(l => l.FromUserId == u.Id && l.ToUserId == currentUser.Id)
        });

        return Ok(result);
    }

    private Dictionary<int, List<int>>? ParseAnswersFilter(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;

        var dict = new Dictionary<int, List<int>>();

        foreach (var p in raw.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = p.Split(':');
            if (parts.Length != 2) continue;

            if (!int.TryParse(parts[0], out int qId)) continue;

            var items = parts[1]
                .Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Where(s => int.TryParse(s, out _))
                .Select(int.Parse)
                .ToList();

            if (items.Count > 0)
                dict[qId] = items;
        }

        return dict;
    }
}

public class ViewedDto
{
    public string UserId { get; set; } = string.Empty;
}
