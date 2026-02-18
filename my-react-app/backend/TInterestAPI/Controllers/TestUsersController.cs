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
    private const string InternalApiKeyHeader = "X-Internal-Api-Key";
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;
    private readonly string? _internalApiKey;

    public TestUsersController(
        UserManager<ApplicationUser> userManager,
        AppDbContext context,
        IConfiguration configuration)
    {
        _userManager = userManager;
        _context = context;
        _internalApiKey = configuration["InternalAuth:ApiKey"];
    }

    // POST api/testusers/create
    [HttpPost("create")]
    public async Task<IActionResult> CreateTestUser([FromBody] TestUserCreateDto dto)
    {
        if (!IsInternalRequestAuthorized())
        {
            return Unauthorized();
        }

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

        // 3.1) Аватары (если переданы)
        var avatarUrls = (dto.AvatarUrls ?? Array.Empty<string>())
            .Select(u => u?.Trim())
            .Where(u => !string.IsNullOrWhiteSpace(u))
            .Select(u => u!)
            .Distinct(StringComparer.Ordinal)
            .ToList();

        string? primaryAvatarUrl = null;
        if (!string.IsNullOrWhiteSpace(dto.PrimaryAvatarUrl))
        {
            primaryAvatarUrl = dto.PrimaryAvatarUrl.Trim();
            if (!avatarUrls.Contains(primaryAvatarUrl, StringComparer.Ordinal))
                avatarUrls.Insert(0, primaryAvatarUrl);
        }

        if (primaryAvatarUrl == null && avatarUrls.Count > 0)
            primaryAvatarUrl = avatarUrls[0];

        if (avatarUrls.Count > 0)
        {
            if (avatarUrls.Count > 10)
                avatarUrls = avatarUrls.Take(10).ToList();

            var now = DateTime.UtcNow;
            _context.UserAvatars.AddRange(avatarUrls.Select(url => new UserAvatar
            {
                UserId = user.Id,
                Url = url,
                IsPrimary = string.Equals(url, primaryAvatarUrl, StringComparison.Ordinal),
                CreatedAt = now
            }));

            if (!string.IsNullOrWhiteSpace(primaryAvatarUrl))
                user.AvatarUrl = primaryAvatarUrl;
        }

        // 4) Автовычисление завершения онбординга
        var completed = OnboardingData.Questions.All(q =>
            normalizedAnswers.TryGetValue(q.Id, out var ids) &&
            ids.Length > 0
        );

        user.IsOnboardingCompleted = dto.IsOnboardingCompleted ?? completed;

        var upd = await _userManager.UpdateAsync(user);
        if (!upd.Succeeded)
            return BadRequest(upd.Errors);

        // 5) Рандомные лайки по существующим пользователям
        if (dto.RandomLikesCount.HasValue && dto.RandomLikesCount.Value > 0)
        {
            var desired = dto.RandomLikesCount.Value;
            var candidateIds = await _context.Users
                .AsNoTracking()
                .Where(u => u.Id != user.Id)
                .Select(u => u.Id)
                .ToListAsync();

            if (candidateIds.Count > 0)
            {
                var count = Math.Min(desired, candidateIds.Count);
                var randomIds = candidateIds
                    .OrderBy(_ => Random.Shared.Next())
                    .Take(count)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                var now = DateTime.UtcNow;
                var likes = randomIds.Select(targetId => new Like
                {
                    FromUserId = user.Id,
                    ToUserId = targetId,
                    CreatedAt = now,
                    IsDislike = false
                }).ToList();

                _context.Likes.AddRange(likes);

                // Опционально: создать взаимные лайки для части пользователей
                var mutualPercent = Math.Clamp(dto.MutualLikesPercent ?? 0, 0, 100);
                List<string> mutualTargets = new();
                if (mutualPercent > 0)
                {
                    var take = (int)Math.Round(randomIds.Count * (mutualPercent / 100.0));
                    if (take > 0)
                    {
                        mutualTargets = randomIds
                            .OrderBy(_ => Random.Shared.Next())
                            .Take(take)
                            .ToList();
                    }
                }

                // Проверим уже существующие обратные лайки/дизлайки
                var existingReverse = await _context.Likes
                    .AsNoTracking()
                    .Where(l => l.ToUserId == user.Id && mutualTargets.Contains(l.FromUserId))
                    .Select(l => new { l.FromUserId, l.IsDislike })
                    .ToListAsync();

                var existingReverseIds = existingReverse.Select(x => x.FromUserId).ToHashSet(StringComparer.Ordinal);
                var existingReverseLikeIds = existingReverse
                    .Where(x => !x.IsDislike)
                    .Select(x => x.FromUserId)
                    .ToHashSet(StringComparer.Ordinal);

                var newReverseIds = mutualTargets
                    .Where(id => !existingReverseIds.Contains(id))
                    .ToList();

                if (newReverseIds.Count > 0)
                {
                    var reverseLikes = newReverseIds.Select(targetId => new Like
                    {
                        FromUserId = targetId,
                        ToUserId = user.Id,
                        CreatedAt = now,
                        IsDislike = false
                    }).ToList();

                    _context.Likes.AddRange(reverseLikes);
                }

                // Если есть взаимные лайки, создадим дружбу
                var mutualFromIds = existingReverseLikeIds
                    .Concat(newReverseIds)
                    .Distinct(StringComparer.Ordinal)
                    .ToList();

                if (mutualFromIds.Count > 0)
                {
                    var pairKeys = mutualFromIds
                        .Select(id => BuildPairKey(user.Id, id))
                        .Distinct()
                        .ToArray();

                    var existingPairKeys = await _context.Friendships
                        .AsNoTracking()
                        .Where(f => pairKeys.Contains(f.PairKey))
                        .Select(f => f.PairKey)
                        .ToListAsync();

                    var newFriendships = mutualFromIds
                        .Where(id => !existingPairKeys.Contains(BuildPairKey(user.Id, id), StringComparer.Ordinal))
                        .Select(id => new Friendship
                        {
                            UserId1 = user.Id,
                            UserId2 = id,
                            PairKey = BuildPairKey(user.Id, id),
                            BecameFriendsAt = now
                        })
                        .ToList();

                    if (newFriendships.Count > 0)
                        _context.Friendships.AddRange(newFriendships);
                }
            }
        }

        await _context.SaveChangesAsync();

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

    // DELETE api/testusers/delete?email=... OR ?userId=... OR ?nickname=...
    // Internal-only: hard delete user and related rows (likes/blocks) that have FK NoAction.
    [HttpDelete("delete")]
    public async Task<IActionResult> DeleteUser([FromQuery] string? email, [FromQuery] string? userId, [FromQuery] string? nickname)
    {
        if (!IsInternalRequestAuthorized())
            return Unauthorized();

        ApplicationUser? user = null;
        if (!string.IsNullOrWhiteSpace(userId))
            user = await _userManager.FindByIdAsync(userId);
        else if (!string.IsNullOrWhiteSpace(email))
            user = await _userManager.FindByEmailAsync(email);
        else if (!string.IsNullOrWhiteSpace(nickname))
        {
            var n = nickname.Trim();
            if (n.Length == 0)
                return BadRequest("Укажите nickname.");

            if (!n.StartsWith('@'))
                n = "@" + n;

            user = await _userManager.Users.FirstOrDefaultAsync(u => u.Nickname == n);
        }
        else
            return BadRequest("Укажите email, userId или nickname.");

        if (user == null)
            return NotFound("Пользователь не найден.");

        var uid = user.Id;

        await using var tx = await _context.Database.BeginTransactionAsync();
        try
        {
            // Must delete rows that reference AspNetUsers with OnDelete(NoAction) first.
            await _context.Likes
                .Where(x => x.FromUserId == uid || x.ToUserId == uid)
                .ExecuteDeleteAsync();

            await _context.UserBlocks
                .Where(x => x.BlockerId == uid || x.BlockedId == uid)
                .ExecuteDeleteAsync();

            // No FK constraints here, but we clean them up too.
            await _context.Friendships
                .Where(x => x.UserId1 == uid || x.UserId2 == uid)
                .ExecuteDeleteAsync();

            await _context.ProfileViews
                .Where(x => x.ViewerId == uid || x.ViewedId == uid)
                .ExecuteDeleteAsync();

            // Covered by cascade, but removing explicitly avoids surprises.
            await _context.OnboardingAnswers.Where(x => x.UserId == uid).ExecuteDeleteAsync();
            await _context.UserAvatars.Where(x => x.UserId == uid).ExecuteDeleteAsync();
            await _context.UserClusters.Where(x => x.UserId == uid).ExecuteDeleteAsync();

            var res = await _userManager.DeleteAsync(user);
            if (!res.Succeeded)
            {
                await tx.RollbackAsync();
                return StatusCode(500, res.Errors.Select(e => e.Description));
            }

            await tx.CommitAsync();
            return Ok(new { message = "Пользователь удалён.", userId = uid, email = user.Email });
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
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

    private bool IsInternalRequestAuthorized()
    {
        if (string.IsNullOrWhiteSpace(_internalApiKey))
        {
            return false;
        }

        if (!Request.Headers.TryGetValue(InternalApiKeyHeader, out var providedKey))
        {
            return false;
        }

        return string.Equals(providedKey.ToString(), _internalApiKey, StringComparison.Ordinal);
    }

    private static string BuildPairKey(string userId1, string userId2)
        => string.CompareOrdinal(userId1, userId2) < 0
            ? $"{userId1}_{userId2}"
            : $"{userId2}_{userId1}";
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

    /// <summary>
    /// Список URL аватаров (любые относительные/абсолютные пути).
    /// </summary>
    public string[]? AvatarUrls { get; set; }

    /// <summary>
    /// Основной аватар (если не указан — берётся первый из AvatarUrls).
    /// </summary>
    public string? PrimaryAvatarUrl { get; set; }

    /// <summary>
    /// Сколько рандомных лайков поставить существующим пользователям.
    /// </summary>
    public int? RandomLikesCount { get; set; }

    /// <summary>
    /// Процент лайков, которые должны стать взаимными (0..100).
    /// </summary>
    public int? MutualLikesPercent { get; set; }
}
