using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Text.Json;
using TInterestAPI.Data;
using TInterestAPI.Services;

[Route("api/[controller]")]
[ApiController]
[Authorize]
public class MatchingController : ControllerBase
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly AppDbContext _context;
    private readonly ILogger<MatchingController> _logger;
    private readonly IDistributedCache _cache;
    private const double MinMatchPercent = 40.0;
    private const double MatchThresholdStepPercent = 5.0;
    private const double AbsoluteMinMatchPercent = 0.0;
    private static readonly TimeSpan BatchSessionTtl = TimeSpan.FromMinutes(45);

    public MatchingController(
        UserManager<ApplicationUser> userManager,
        AppDbContext context,
        ILogger<MatchingController> logger,
        IDistributedCache cache)
    {
        _userManager = userManager;
        _context = context;
        _logger = logger;
        _cache = cache;
    }

    // 1) Batch - пачка карточек
    [HttpGet("batch")]
    public async Task<IActionResult> GetBatch(
        [FromQuery] int count = 30,
        [FromQuery] string? sessionId = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);

        var session = await GetOrCreateBatchSessionAsync(sessionId, currentUser.Id);
        var batchSessionId = session.SessionId;
        var seenIds = session.SeenIds;
        Response.Headers["X-Match-Session"] = batchSessionId;

        LogDiag("Start GetBatch: userId={UserId}, onboarding={Onboarding}, count={Count}",
            currentUser.Id, currentUser.IsOnboardingCompleted, count);

        if (!currentUser.IsOnboardingCompleted)
            return BadRequest("Сначала пройдите анкету");

        // Диагностика — опционально (в проде можно убрать)
        var totalUsers = await _context.Users.AsNoTracking().CountAsync();
        var onboardedUsers = await _context.Users.AsNoTracking().CountAsync(u => u.IsOnboardingCompleted);
        LogDiag("Users: total={Total}, onboarded={Onboarded}", totalUsers, onboardedUsers);

        // Мои кластеры (топ-5)
        var myClusters = await _context.UserClusters
            .AsNoTracking()
            .Where(x => x.UserId == currentUser.Id)
            .OrderByDescending(x => x.IsPrimary)
            .ThenByDescending(x => x.Score)
            .Take(5)
            .Select(x => new { x.ClusterId, x.Score, x.IsPrimary })
            .ToListAsync();

        if (myClusters.Count == 0)
            return BadRequest("Кластеры не рассчитаны. Перепройдите/сохраните анкету.");

        var myClusterIds = myClusters.Select(x => x.ClusterId).Distinct().ToArray();
        var myPrimaryIds = myClusters.Where(x => x.IsPrimary).Select(x => x.ClusterId).Distinct().ToArray();

        LogDiag("MyClusters: count={Cnt}", myClusters.Count);
        foreach (var c in myClusters)
            LogDiag("Cluster: id={ClusterId}, score={Score}, primary={Primary}", c.ClusterId, c.Score, c.IsPrimary);

        LogDiag("myClusterIds: [{Ids}]", string.Join(",", myClusterIds));
        LogDiag("myPrimaryIds: [{Ids}]", string.Join(",", myPrimaryIds));

        // cutoff на просмотры
        var cutoffDate = DateTime.UtcNow.AddDays(-30);

        // Ответы текущего пользователя (по всем 7 вопросам)
        var currentAnswers = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == currentUser.Id)
            .ToDictionaryAsync(a => a.QuestionId, a => a.SelectedOptionIds ?? Array.Empty<int>());

        LogDiag("Current answers: countQuestions={Cnt}", currentAnswers.Count);
        foreach (var kv in currentAnswers.OrderBy(x => x.Key))
        {
            var len = kv.Value?.Length ?? 0;
            LogDiag("Answer q={QId}: len={Len} [{Vals}]",
                kv.Key, len, len == 0 ? "" : string.Join(",", kv.Value ?? Array.Empty<int>()));
        }

        // Результаты
        var selectedIds = new List<string>(capacity: count);
        var selectedIdSet = new HashSet<string>(StringComparer.Ordinal);
        var selectedScores = new Dictionary<string, double>(capacity: count, StringComparer.Ordinal);
        var scoredPool = new Dictionary<string, double>(StringComparer.Ordinal);

        // Главный рычаг скорости: сколько кандидатов берём на страницу ранжирования
        int preselect = Math.Clamp(count * 12, 60, 200);
        var excludeIds = seenIds.Count > 0 ? seenIds.ToArray() : Array.Empty<string>();

        var candidateCount = await _context.CandidateRankRows
            .FromSqlInterpolated($@"
WITH my AS (
    SELECT uc.""ClusterId"", uc.""Score"", uc.""IsPrimary""
    FROM ""UserClusters"" uc
    WHERE uc.""UserId"" = {currentUser.Id}
      AND uc.""ClusterId"" = ANY ({myClusterIds})
),
cand_cluster AS (
    SELECT (uc.""UserId"")::text AS ""Id"",
           COUNT(*)::int AS ""OverlapCount"",
           SUM(LEAST(uc.""Score"", my.""Score""))::double precision AS ""OverlapWeight"",
           BOOL_OR(my.""IsPrimary"") AS ""HitsPrimary""
    FROM ""UserClusters"" uc
    JOIN my ON my.""ClusterId"" = uc.""ClusterId""
    WHERE uc.""UserId"" <> {currentUser.Id}
    GROUP BY uc.""UserId""
),
cand_rank AS (
    SELECT (u.""Id"")::text as ""Id"",
           COALESCE(cc.""OverlapWeight"", 0)::double precision AS ""OverlapWeight"",
           COALESCE(cc.""OverlapCount"", 0)::int AS ""OverlapCount"",
           COALESCE(cc.""HitsPrimary"", FALSE) AS ""HitsPrimary""
    FROM ""AspNetUsers"" u
    LEFT JOIN cand_cluster cc ON (u.""Id"")::text = cc.""Id""
    WHERE u.""IsOnboardingCompleted"" = TRUE
      AND (u.""Id"")::text <> {currentUser.Id}
      AND NOT ((u.""Id"")::text = ANY ({excludeIds}))
      AND NOT EXISTS (
          SELECT 1 FROM ""ProfileViews"" p
          WHERE p.""ViewerId"" = {currentUser.Id}
            AND p.""ViewedAt"" >= {cutoffDate}
            AND p.""ViewedId"" = u.""Id""
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {currentUser.Id}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = FALSE
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {currentUser.Id}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = TRUE
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""UserBlocks"" b
          WHERE (b.""BlockerId"" = {currentUser.Id} AND b.""BlockedId"" = u.""Id"")
             OR (b.""BlockerId"" = u.""Id"" AND b.""BlockedId"" = {currentUser.Id})
      )
)
SELECT ""Id"", ""OverlapWeight"", ""OverlapCount"", ""HitsPrimary""
FROM cand_rank
")
            .AsNoTracking()
            .CountAsync();

        if (candidateCount == 0)
            return Ok(Array.Empty<object>());

        int page = 0;
        int maxPages = Math.Max(1, (int)Math.Ceiling(candidateCount / (double)preselect));
        const int baseOffset = 0;
        double currentThreshold = MinMatchPercent;

        LogDiag("Batch session: id={SessionId}, seen={Seen}, candCount={CandCount}, maxPages={MaxPages}, threshold={Threshold}",
            batchSessionId, seenIds.Count, candidateCount, maxPages, currentThreshold);

        // Диагностика исключений (опционально)
        var viewedExcluded = await _context.ProfileViews.AsNoTracking()
            .Where(v => v.ViewerId == currentUser.Id && v.ViewedAt >= cutoffDate)
            .Select(v => v.ViewedId)
            .Distinct()
            .CountAsync();

        var likedExcluded = await _context.Likes.AsNoTracking()
            .Where(l => l.FromUserId == currentUser.Id && !l.IsDislike)
            .Select(l => l.ToUserId)
            .Distinct()
            .CountAsync();

        LogDiag("Excluded: viewedLast30d={ViewedCnt}, likedByMe={LikedCnt}", viewedExcluded, likedExcluded);

        void AddFromScoredPool(double minScore)
        {
            foreach (var kv in scoredPool.OrderByDescending(x => x.Value).ThenBy(x => x.Key))
            {
                if (kv.Value < minScore)
                    break;

                if (!selectedIdSet.Add(kv.Key))
                    continue;

                selectedIds.Add(kv.Key);
                selectedScores[kv.Key] = kv.Value;

                if (selectedIds.Count >= count)
                    return;
            }
        }

        while (selectedIds.Count < count && page < maxPages)
        {
            if (baseOffset + page * preselect >= candidateCount)
                break;

            var swTotal = Stopwatch.StartNew();
            var swRank = Stopwatch.StartNew();

            // 1) Rank: получаем Id кандидатов и overlap-метрики (быстрый этап на SQL)
            // !!! ФИКС: приводим Id к ::text, чтобы дальше всё было string и не было text=uuid
            var ranked = await _context.CandidateRankRows
                .FromSqlInterpolated($@"
WITH my AS (
    SELECT uc.""ClusterId"", uc.""Score"", uc.""IsPrimary""
    FROM ""UserClusters"" uc
    WHERE uc.""UserId"" = {currentUser.Id}
      AND uc.""ClusterId"" = ANY ({myClusterIds})
),
cand_cluster AS (
    SELECT (uc.""UserId"")::text AS ""Id"",
           COUNT(*)::int AS ""OverlapCount"",
           SUM(LEAST(uc.""Score"", my.""Score""))::double precision AS ""OverlapWeight"",
           BOOL_OR(my.""IsPrimary"") AS ""HitsPrimary""
    FROM ""UserClusters"" uc
    JOIN my ON my.""ClusterId"" = uc.""ClusterId""
    WHERE uc.""UserId"" <> {currentUser.Id}
    GROUP BY uc.""UserId""
),
cand_rank AS (
    SELECT (u.""Id"")::text as ""Id"",
           COALESCE(cc.""OverlapWeight"", 0)::double precision AS ""OverlapWeight"",
           COALESCE(cc.""OverlapCount"", 0)::int AS ""OverlapCount"",
           COALESCE(cc.""HitsPrimary"", FALSE) AS ""HitsPrimary""
    FROM ""AspNetUsers"" u
    LEFT JOIN cand_cluster cc ON (u.""Id"")::text = cc.""Id""
    WHERE u.""IsOnboardingCompleted"" = TRUE
      AND (u.""Id"")::text <> {currentUser.Id}
      AND NOT ((u.""Id"")::text = ANY ({excludeIds}))
      AND NOT EXISTS (
          SELECT 1 FROM ""ProfileViews"" p
          WHERE p.""ViewerId"" = {currentUser.Id}
            AND p.""ViewedAt"" >= {cutoffDate}
            AND p.""ViewedId"" = u.""Id""
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {currentUser.Id}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = FALSE
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {currentUser.Id}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = TRUE
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""UserBlocks"" b
          WHERE (b.""BlockerId"" = {currentUser.Id} AND b.""BlockedId"" = u.""Id"")
             OR (b.""BlockerId"" = u.""Id"" AND b.""BlockedId"" = {currentUser.Id})
      )
)
SELECT ""Id"", ""OverlapWeight"", ""OverlapCount"", ""HitsPrimary""
FROM cand_rank
ORDER BY ""HitsPrimary"" DESC, ""OverlapWeight"" DESC, ""OverlapCount"" DESC, ""Id""
LIMIT {preselect} OFFSET {baseOffset + page * preselect};
")
                .AsNoTracking()
                .ToListAsync();

            swRank.Stop();

            LogDiag("SQL ranked returned: count={Cnt} (page={Page}, preselect={Preselect})",
                ranked.Count, page, preselect);

            if (ranked.Count > 0)
            {
                foreach (var r in ranked.Take(10))
                    LogDiag("RankRow: id={Id}, w={W}, overlapCnt={OC}, hitsPrimary={HP}",
                        r.Id, r.OverlapWeight, r.OverlapCount, r.HitsPrimary);
            }

            if (ranked.Count == 0)
                break;

            // 2) Догружаем ответы для всех кандидатов текущей страницы и считаем точный score.
            var topIds = ranked
                .Select(r => r.Id)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToArray();

            var swLoadAnswers = Stopwatch.StartNew();

            var answers = await _context.OnboardingAnswers
                .AsNoTracking()
                .Where(o => topIds.Contains(o.UserId) && o.QuestionId >= 1 && o.QuestionId <= 7)
                .Select(o => new { o.UserId, o.QuestionId, o.SelectedOptionIds })
                .ToListAsync();

            var answersByUser = answers
                .GroupBy(a => a.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g.ToDictionary(x => x.QuestionId, x => x.SelectedOptionIds ?? Array.Empty<int>())
                );

            swLoadAnswers.Stop();

            LogDiag("Answers loaded (ranked page): candidates={TopN}, rows={Rows}, distinctUsers={Users}",
                topIds.Length, answers.Count, answersByUser.Count);

            // 3) Match: точный скоринг по всем вопросам.
            var swMatch = Stopwatch.StartNew();

            double scoreMax = double.MinValue;
            double scoreSum = 0;
            int scored = 0;
            int selectedBeforePage = selectedIds.Count;

            foreach (var r in ranked)
            {
                // Уже был показан в рамках сессии
                if (seenIds.Contains(r.Id))
                    continue;
                // Уже добавлен ранее
                if (selectedIdSet.Contains(r.Id))
                    continue;

                answersByUser.TryGetValue(r.Id, out var candAnswers);
                candAnswers ??= new Dictionary<int, int[]>();

                double scorePercent = CalculateMatchScore(
                        currentAnswers,
                        candAnswers,
                        logger: null,
                        contextTag: null)
                    * 100.0;

                scored++;
                scoreSum += scorePercent;
                if (scorePercent > scoreMax) scoreMax = scorePercent;

                scoredPool[r.Id] = scorePercent;

                if (scored <= 15)
                {
                    LogDiag("Score sample: cand={Id}, score={Score}, w={W}, hitsPrimary={HP}",
                        r.Id, Math.Round(scorePercent, 1), r.OverlapWeight, r.HitsPrimary);
                }

                if (scorePercent >= currentThreshold)
                {
                    selectedIdSet.Add(r.Id);
                    selectedIds.Add(r.Id);
                    selectedScores[r.Id] = scorePercent;

                    if (selectedIds.Count >= count)
                        break;
                }
            }

            swMatch.Stop();

            var scoreAvg = scored == 0 ? 0 : scoreSum / scored;
            var selectedAddedThisPage = selectedIds.Count - selectedBeforePage;

            LogDiag("Scoring summary page={Page}: scored={Scored}, passedThisPage={Passed}, selectedTotal={Selected}, threshold={Threshold}, max={Max}, avg={Avg}",
                page, scored, selectedAddedThisPage, selectedIds.Count, Math.Round(currentThreshold, 1),
                scored == 0 ? 0 : Math.Round(scoreMax, 1),
                Math.Round(scoreAvg, 1));

            if (selectedIds.Count < count &&
                selectedAddedThisPage == 0 &&
                currentThreshold > AbsoluteMinMatchPercent)
            {
                var oldThreshold = currentThreshold;
                currentThreshold = Math.Max(AbsoluteMinMatchPercent, currentThreshold - MatchThresholdStepPercent);
                LogDiag("Lowering threshold (page fallback): from={From} to={To}", oldThreshold, currentThreshold);
                AddFromScoredPool(currentThreshold);
            }

            swTotal.Stop();
            _logger.LogInformation(
                "GetBatch timings: total={TotalMs}ms, rank={RankMs}ms, loadAnswers={LoadMs}ms, match={MatchMs}ms, page={Page}, preselect={Preselect}, ranked={Ranked}, selectedTotal={SelectedTotal}, threshold={Threshold}",
                swTotal.ElapsedMilliseconds,
                swRank.ElapsedMilliseconds,
                swLoadAnswers.ElapsedMilliseconds,
                swMatch.ElapsedMilliseconds,
                page,
                preselect,
                topIds.Length,
                selectedIds.Count,
                Math.Round(currentThreshold, 1)
            );

            page++;
        }

        while (selectedIds.Count < count && currentThreshold > AbsoluteMinMatchPercent)
        {
            var oldThreshold = currentThreshold;
            currentThreshold = Math.Max(AbsoluteMinMatchPercent, currentThreshold - MatchThresholdStepPercent);
            LogDiag("Lowering threshold (final fallback): from={From} to={To}", oldThreshold, currentThreshold);
            AddFromScoredPool(currentThreshold);
        }

        var selected = new List<CandidateLite>(capacity: selectedIds.Count);

        if (selectedIds.Count > 0)
        {
            var selectedIdsArray = selectedIds.ToArray();

            var selectedAnswers = await _context.OnboardingAnswers
                .AsNoTracking()
                .Where(o => selectedIdsArray.Contains(o.UserId) && o.QuestionId >= 1 && o.QuestionId <= 7)
                .Select(o => new { o.UserId, o.QuestionId, o.SelectedOptionIds })
                .ToListAsync();

            var selectedAnswersByUser = selectedAnswers
                .GroupBy(a => a.UserId)
                .ToDictionary(
                    g => g.Key,
                    g => g.ToDictionary(x => x.QuestionId, x => x.SelectedOptionIds ?? Array.Empty<int>())
                );

            var profiles = await _context.Users
                .AsNoTracking()
                .Where(u => selectedIdsArray.Contains(u.Id))
                .Select(u => new CandidateLite
                {
                    Id = u.Id,
                    FirstName = u.FirstName,
                    LastName = u.LastName,
                    Nickname = u.Nickname,
                    Bio = u.Bio,
                    City = u.City,
                    JobTitle = u.JobTitle,
                    AvatarUrl = u.AvatarUrl,
                    Answers = new Dictionary<int, int[]>()
                })
                .ToListAsync();

            var profilesById = profiles.ToDictionary(p => p.Id, StringComparer.Ordinal);

            foreach (var id in selectedIds)
            {
                if (!profilesById.TryGetValue(id, out var profile))
                    continue;

                if (selectedAnswersByUser.TryGetValue(id, out var ans))
                    profile.Answers = ans;

                selected.Add(profile);
            }
        }

        // 5) Лайки пачкой (только по выбранным)
        var targetIds = selected.Select(u => u.Id).ToList();

        var likes = targetIds.Count == 0
            ? new List<Like>()
            : await _context.Likes.AsNoTracking()
                .Where(l =>
                    !l.IsDislike &&
                    ((l.FromUserId == currentUser.Id && targetIds.Contains(l.ToUserId)) ||
                     (l.ToUserId == currentUser.Id && targetIds.Contains(l.FromUserId))))
                .ToListAsync();

        var likeSet = likes.Select(l => (From: l.FromUserId, To: l.ToUserId)).ToHashSet();

        // 6) Сбор карточек
        var result = selected
            .Select(u =>
            {
                selectedScores.TryGetValue(u.Id, out var scorePercent);
                return BuildProfileCardLite(currentUser, u, likeSet, scorePercent, currentAnswers);
            })
            .OrderByDescending(c => (double)c.MatchPercentage)
            .ToList();

        foreach (var user in selected)
            seenIds.Add(user.Id);

        await SaveBatchSessionAsync(batchSessionId, currentUser.Id, seenIds);

        return Ok(result);
    }


    // 2) Фронтенд сообщает просмотр
    [HttpPost("viewed")]
    public async Task<IActionResult> MarkAsViewed(
        [FromBody] ViewedDto dto,
        [FromQuery] string? sessionId = null)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        if (string.IsNullOrWhiteSpace(sessionId) &&
            Request.Headers.TryGetValue("X-Match-Session", out var sessionHeader))
            sessionId = sessionHeader.ToString();

        var viewedId = dto.UserId?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(viewedId))
            return BadRequest("userId обязателен");

        if (await IsBlockedAsync(currentUser.Id, viewedId))
        {
            await RemoveFromBatchSessionAsync(sessionId, currentUser.Id, viewedId);
            return Ok();
        }

        var existingView = await _context.ProfileViews
            .FirstOrDefaultAsync(v => v.ViewerId == currentUser.Id && v.ViewedId == viewedId);

        if (existingView == null)
        {
            _context.ProfileViews.Add(new ProfileView
            {
                ViewerId = currentUser.Id,
                ViewedId = viewedId,
                ViewedAt = DateTime.UtcNow
            });
        }
        else
        {
            existingView.ViewedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();

        await RemoveFromBatchSessionAsync(sessionId, currentUser.Id, viewedId);

        return Ok();
    }

    // 3) История просмотров
    [HttpGet("history")]
    public async Task<IActionResult> GetHistory([FromQuery] int offset = 0, [FromQuery] int limit = 20)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        limit = Math.Clamp(limit, 1, 100);
        offset = Math.Max(0, offset);

        var baseQuery = _context.ProfileViews
            .AsNoTracking()
            .Where(v => v.ViewerId == currentUser.Id)
            .OrderByDescending(v => v.ViewedAt)
            .Skip(offset);

        // Берём limit+1, чтобы понять есть ли следующая страница
        var views = await baseQuery.Take(limit + 1).ToListAsync();

        bool hasMore = views.Count > limit;
        if (hasMore) views = views.Take(limit).ToList();

        // Вытаскиваем ids просмотренных
        var targetIds = views
            .Select(v => v.ViewedId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        var blockedIds = await GetBlockedUserIdsAsync(currentUser.Id);
        if (blockedIds.Count > 0)
        {
            targetIds = targetIds
                .Where(id => !blockedIds.Contains(id))
                .ToList();
        }

        // ответы текущего
        var currentAnswers = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == currentUser.Id)
            .ToDictionaryAsync(a => a.QuestionId, a => a.SelectedOptionIds ?? Array.Empty<int>());

        // Грузим пользователей (только тех, кто реально существует)
        // Важно: если ViewedId у вас на самом деле Nickname — см. блок ниже "Если ViewedId = Nickname"
        var users = await _context.Users
            .AsNoTracking()
            .Where(u => targetIds.Contains(u.Id))
            .Include(u => u.OnboardingAnswers)
            .ToListAsync();

        var usersById = users.ToDictionary(u => u.Id);

        // Лайки (можно сузить, но оставляем как было)
        var likes = await _context.Likes
            .AsNoTracking()
            .Where(l =>
                !l.IsDislike &&
                (targetIds.Contains(l.ToUserId) || targetIds.Contains(l.FromUserId)))
            .ToListAsync();

        int skipped = 0;

        var result = new List<object>(views.Count);

        foreach (var v in views)
        {
            // Не падаем, если user не найден
            if (!usersById.TryGetValue(v.ViewedId, out var targetUser))
            {
                skipped++;
                continue;
            }

            var candAnswers = (targetUser.OnboardingAnswers ?? new List<OnboardingAnswer>())
                .GroupBy(a => a.QuestionId)
                .ToDictionary(g => g.Key, g => g.First().SelectedOptionIds);

            var scorePercent = CalculateMatchScore(currentAnswers, candAnswers) * 100.0;

            result.Add(BuildProfileCard(currentUser, targetUser, likes, scorePercent, currentAnswers));
        }

        // nextOffset — смещаемся на количество просмотренных записей истории (не карточек),
        // чтобы пагинация не "зациклилась", даже если часть записей пропущена
        return Ok(new
        {
            items = result,
            nextOffset = offset + views.Count,
            hasMore,
            skipped
        });
    }

    [HttpPost("recycle-viewed")]
    public async Task<IActionResult> RecycleViewed([FromQuery] double ratio = 0.7)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        ratio = Math.Clamp(ratio, 0.1, 1.0);

        var removedIds = await RecycleRecentProfileViewsAsync(currentUser.Id, ratio);

        return Ok(new
        {
            removedIds,
            removedCount = removedIds.Count
        });
    }


    // ----------------- DTO / HELPERS -----------------

    private sealed class CandidateLite
    {
        public string Id { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Nickname { get; set; } = string.Empty;
        public string? Bio { get; set; }
        public string? City { get; set; }
        public string? JobTitle { get; set; }
        public string? AvatarUrl { get; set; }
        public Dictionary<int, int[]> Answers { get; set; } = new();
    }

    private dynamic BuildProfileCardLite(
        ApplicationUser currentUser,
        CandidateLite targetUser,
        HashSet<(string From, string To)> likeSet,
        double matchPercent,
        Dictionary<int, int[]> currentAnswers)
    {
        bool likedByMe = likeSet.Contains((currentUser.Id, targetUser.Id));
        bool likedMe = likeSet.Contains((targetUser.Id, currentUser.Id));

        var answersInfo = BuildMatchingAnswersInfo(currentAnswers, targetUser.Answers);

        return new
        {
            targetUser.Id,
            targetUser.FirstName,
            targetUser.LastName,
            targetUser.Nickname,
            targetUser.Bio,
            targetUser.City,
            targetUser.JobTitle,
            AvatarUrl = targetUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
            MatchPercentage = Math.Round(matchPercent, 1),
            Answers = answersInfo,
            isLikedByMe = likedByMe,
            isMutual = likedByMe && likedMe
        };
    }

    private dynamic BuildProfileCard(
        ApplicationUser currentUser,
        ApplicationUser targetUser,
        List<Like> likePool,
        double matchPercent,
        Dictionary<int, int[]> currentAnswers)
    {
        bool likedByMe = likePool.Any(l => l.FromUserId == currentUser.Id && l.ToUserId == targetUser.Id);
        bool likedMe = likePool.Any(l => l.FromUserId == targetUser.Id && l.ToUserId == currentUser.Id);

        var targetAnswers = (targetUser.OnboardingAnswers ?? new List<OnboardingAnswer>())
            .GroupBy(a => a.QuestionId)
            .ToDictionary(g => g.Key, g => g.First().SelectedOptionIds ?? Array.Empty<int>());

        var answersInfo = BuildMatchingAnswersInfo(currentAnswers, targetAnswers);

        return new
        {
            targetUser.Id,
            targetUser.FirstName,
            targetUser.LastName,
            targetUser.Nickname,
            targetUser.Bio,
            targetUser.City,
            targetUser.JobTitle,
            AvatarUrl = targetUser.AvatarUrl ?? "/avatars/default-avatar.jpg",
            MatchPercentage = Math.Round(matchPercent, 1),
            Answers = answersInfo,
            isLikedByMe = likedByMe,
            isMutual = likedByMe && likedMe
        };
    }

    private static List<object> BuildMatchingAnswersInfo(
        Dictionary<int, int[]> currentAnswers,
        Dictionary<int, int[]> targetAnswers)
    {
        var result = new List<object>();

        foreach (var a in targetAnswers.OrderBy(x => x.Key))
        {
            var set2 = Normalize(a.Value ?? Array.Empty<int>());
            if (set2.Length == 0)
                continue;

            var set1 = currentAnswers.TryGetValue(a.Key, out var curRaw) && curRaw is { Length: > 0 }
                ? Normalize(curRaw)
                : Array.Empty<int>();

            var common = set1.Intersect(set2).ToArray();
            var remaining = set2.Except(common).ToArray();
            var displayIds = common.Concat(remaining).ToArray();
            if (displayIds.Length == 0)
                continue;

            var q = OnboardingData.Questions.First(x => x.Id == a.Key);

            result.Add(new
            {
                QuestionId = a.Key,
                Question = q.Text,
                Selected = displayIds
                    .Select(id => q.Options.FirstOrDefault(o => o.Id == id)?.Text ?? $"#{id}")
                    .ToList()
            });
        }

        return result;
    }

    /// <summary>
    /// Точный скоринг по 7 вопросам. Возвращает 0..1.
    /// Если у инициатора нет ответа по вопросу - пропускаем.
    /// Если у кандидата нет ответа по вопросу, а у инициатора есть - считаем 0 за вопрос.
    /// </summary>
    private static double CalculateMatchScore(
        Dictionary<int, int[]> a1,
        Dictionary<int, int[]> a2,
        ILogger? logger = null,
        string? contextTag = null)
    {
        double weightedSum = 0.0;
        double usedWeightSum = 0.0;
        double skippedWeightSum = 0.0;

        logger?.LogInformation("[MATCH]{Tag} Start. a1Keys={A1Keys}, a2Keys={A2Keys}",
            contextTag ?? "",
            string.Join(",", a1.Keys.OrderBy(x => x)),
            string.Join(",", a2.Keys.OrderBy(x => x)));

        for (int q = 1; q <= 7; q++)
        {
            var w = OnboardingData.QuestionWeights[q];

            if (!a1.TryGetValue(q, out var raw1) || raw1 is null || raw1.Length == 0)
            {
                skippedWeightSum += w;
                logger?.LogWarning("[MATCH]{Tag} Q{Q} SKIP: a1 missing/empty. Weight={W}", contextTag ?? "", q, w);
                continue;
            }

            var set1 = Normalize(raw1);
            if (set1.Length == 0)
            {
                skippedWeightSum += w;
                logger?.LogWarning("[MATCH]{Tag} Q{Q} SKIP: a1 normalized empty. raw1=[{R1}] set1=[{S1}] Weight={W}",
                    contextTag ?? "", q,
                    string.Join(",", raw1),
                    string.Join(",", set1),
                    w);
                continue;
            }

            usedWeightSum += w;

            if (!a2.TryGetValue(q, out var raw2) || raw2 is null || raw2.Length == 0)
            {
                logger?.LogWarning("[MATCH]{Tag} Q{Q} ZERO: a2 missing/empty. Weight={W}", contextTag ?? "", q, w);
                continue;
            }

            var set2 = Normalize(raw2);
            if (set2.Length == 0)
            {
                logger?.LogWarning("[MATCH]{Tag} Q{Q} ZERO: a2 normalized empty. raw2=[{R2}] set2=[{S2}] Weight={W}",
                    contextTag ?? "", q,
                    string.Join(",", raw2),
                    string.Join(",", set2),
                    w);
                continue;
            }

            int otherId = OnboardingData.OtherOptionIds[q];

            bool o1 = Array.IndexOf(set1, otherId) >= 0;
            bool o2 = Array.IndexOf(set2, otherId) >= 0;

            int inter = set1.Intersect(set2).Count();
            int union = set1.Union(set2).Count();
            double similarity = union == 0 ? 0.0 : (double)inter / union;

            double mi = CalcMiMulti(set1, set2, otherId);

            double contrib = mi * w;
            weightedSum += contrib;

            logger?.LogInformation(
                "[MATCH]{Tag} Q{Q} raw1=[{R1}] raw2=[{R2}] set1=[{S1}] set2=[{S2}] otherId={Other} o1={O1} o2={O2} inter={Inter} union={Union} jac={Jac:F4} mi={Mi:F4} w={W:F2} contrib={Contrib:F4}",
                contextTag ?? "",
                q,
                string.Join(",", raw1), string.Join(",", raw2),
                string.Join(",", set1), string.Join(",", set2),
                otherId, o1, o2,
                inter, union, similarity, mi, w, contrib);
        }

        double finalScore = usedWeightSum > 0 ? (weightedSum / usedWeightSum) : 0.0;

        logger?.LogInformation(
            "[MATCH]{Tag} END weightedSum={Sum:F4} usedWeightSum={UsedW:F2} skippedWeightSum={SkipW:F2} finalScore={Final:P1}",
            contextTag ?? "",
            weightedSum, usedWeightSum, skippedWeightSum,
            finalScore);

        return finalScore;
    }

    private static int[] Normalize(int[] arr)
    {
        // убираем мусор и дубликаты
        return arr.Where(x => x > 0).Distinct().ToArray();
    }

    /// <summary>
    /// Mi для мультивыбора.
    /// </summary>
    private static double CalcMiMulti(int[] set1, int[] set2, int otherId)
    {
        bool o1 = Array.IndexOf(set1, otherId) >= 0;
        bool o2 = Array.IndexOf(set2, otherId) >= 0;

        // спец-правило “Другое”
        if (o1 && o2) return 0.25;
        if (o1 || o2) return 0.2;

        int inter = set1.Intersect(set2).Count();
        int union = set1.Union(set2).Count();
        double similarity = union == 0 ? 0.0 : (double)inter / union;

        if (similarity <= 0.0) return 0.0;
        if (similarity < 0.5) return 0.3;
        if (Math.Abs(similarity - 0.5) < 1e-12) return 0.5;
        if (similarity < 1.0) return 0.75;
        return 1.0;
    }


    // Лента (feed) — оставил вашу реализацию без изменений
    // внутри контроллера (там же, где у вас GetFeedByClusters)

    // DTO курсора (добавили Qh)
    public class FeedCursorDto
    {
        public int Qh { get; set; }              // NEW
        public int Hp { get; set; }
        public double OverlapWeight { get; set; }
        public int OverlapCount { get; set; }
        public string Id { get; set; } = string.Empty;
    }

    [HttpGet("feed")]
    public async Task<IActionResult> GetFeedByClusters(
        [FromQuery] int count = 20,

        // фильтры
        [FromQuery] string? city = null,
        [FromQuery] int? minAge = null,
        [FromQuery] int? maxAge = null,
        [FromQuery] string? jobTitle = null,
        [FromQuery] string? hobbies = null, // ids для Q1: 101..108, например "101,104"
        [FromQuery] string? q = null,       // поиск по FirstName/LastName или Nickname через @

        // keyset cursor
        [FromQuery] string? cursor = null
    )
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        if (!currentUser.IsOnboardingCompleted)
            return BadRequest("Пройдите анкету");

        count = Math.Clamp(count, 1, 100);

        // 1) Мои кластеры (топ-5)
        var myClusters = await _context.UserClusters
            .AsNoTracking()
            .Where(x => x.UserId == currentUser.Id)
            .OrderByDescending(x => x.IsPrimary)
            .ThenByDescending(x => x.Score)
            .Take(5)
            .Select(x => new { x.ClusterId, x.Score, x.IsPrimary })
            .ToListAsync();

        if (myClusters.Count == 0)
            return BadRequest("Кластеры не рассчитаны. Перепройдите/сохраните анкету.");

        var myClusterIds = myClusters.Select(x => x.ClusterId).Distinct().ToArray();

        // 2) Фильтры: возраст -> границы BirthDate (DateOnly)
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        DateOnly? minBirthDate = null; // кандидаты должны быть >= minBirthDate (не старше maxAge)
        DateOnly? maxBirthDate = null; // кандидаты должны быть <= maxBirthDate (не младше minAge)

        if (minAge.HasValue)
            maxBirthDate = today.AddYears(-minAge.Value); // BirthDate <= this

        if (maxAge.HasValue)
            minBirthDate = today.AddYears(-(maxAge.Value + 1)).AddDays(1); // BirthDate >= this

        // 3) Хобби (Q1)
        var hobbyIds = ParseIntList(hobbies);
        var hobbyArr = hobbyIds.Count > 0 ? hobbyIds.ToArray() : Array.Empty<int>();

        // 4) q normalise (и валидация "@")
        var qNorm = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        if (!string.IsNullOrWhiteSpace(qNorm) && qNorm == "@")
            return BadRequest("Введите никнейм после @");

        // 5) Cursor decode (валидируем, чтобы не падать)
        FeedCursorDto? cur = null;
        if (!string.IsNullOrWhiteSpace(cursor))
        {
            try { cur = DecodeCursor(cursor); }
            catch { return BadRequest("Invalid cursor"); }
        }

        // 6) Ранжирование + фильтры + keyset pagination
        List<CandidateRankRowWithKeys> ranked;

        if (cur == null)
        {
            ranked = await _context.Set<CandidateRankRowWithKeys>()
                .FromSqlInterpolated($@"
WITH params AS (
    SELECT
        {city}::text         AS city,
        {jobTitle}::text     AS job,
        {qNorm}::text        AS q,
        {minBirthDate}::date AS min_bd,
        {maxBirthDate}::date AS max_bd,
        {hobbyArr}::int[]    AS hobby
),
my AS (
    SELECT uc.""ClusterId"", uc.""Score"", uc.""IsPrimary""
    FROM ""UserClusters"" uc
    WHERE uc.""UserId"" = {currentUser.Id}
      AND uc.""ClusterId"" = ANY ({myClusterIds})
),
cand_cluster AS (
    SELECT uc.""UserId"" AS ""Id"",
           COUNT(*)::int AS ""OverlapCount"",
           SUM(LEAST(uc.""Score"", my.""Score""))::double precision AS ""OverlapWeight"",
           BOOL_OR(my.""IsPrimary"") AS ""HitsPrimary""
    FROM ""UserClusters"" uc
    JOIN my ON my.""ClusterId"" = uc.""ClusterId""
    WHERE uc.""UserId"" <> {currentUser.Id}
    GROUP BY uc.""UserId""
),
cand_filtered AS (
    SELECT
        u.""Id"" AS ""Id"",
        COALESCE(cc.""OverlapWeight"", 0)::double precision AS ""OverlapWeight"",
        COALESCE(cc.""OverlapCount"", 0)::int AS ""OverlapCount"",
        COALESCE(cc.""HitsPrimary"", FALSE) AS ""HitsPrimary"",
        (CASE WHEN COALESCE(cc.""HitsPrimary"", FALSE) THEN 1 ELSE 0 END) AS hp,

        -- q НЕ фильтрует, а только повышает в выдаче (qh = 1/0)
        (CASE
            WHEN params.q IS NULL OR params.q = '' THEN 0
            WHEN LEFT(params.q, 1) = '@' THEN
                CASE WHEN u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%') THEN 1 ELSE 0 END
            ELSE
                CASE WHEN
                    ((COALESCE(u.""FirstName"", '') || ' ' || COALESCE(u.""LastName"", '')) ILIKE ('%' || params.q || '%') OR (COALESCE(u.""LastName"", '') || ' ' || COALESCE(u.""FirstName"", '')) ILIKE ('%' || params.q || '%'))
                    OR
                    (u.""LastName""  IS NOT NULL AND u.""LastName""  ILIKE ('%' || params.q || '%'))
                THEN 1 ELSE 0 END
         END) AS qh

    FROM ""AspNetUsers"" u
    LEFT JOIN cand_cluster cc ON u.""Id"" = cc.""Id""
    CROSS JOIN params
    WHERE u.""Id"" <> {currentUser.Id}
      AND NOT EXISTS (
          SELECT 1 FROM ""UserBlocks"" b
          WHERE (b.""BlockerId"" = {currentUser.Id} AND b.""BlockedId"" = u.""Id"")
             OR (b.""BlockerId"" = u.""Id"" AND b.""BlockedId"" = {currentUser.Id})
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {currentUser.Id}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = TRUE
      )
      AND (
          params.q IS NULL OR params.q = '' OR
          (LEFT(params.q, 1) = '@' AND u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%')) OR
          (LEFT(params.q, 1) <> '@' AND (
              ((COALESCE(u.""FirstName"", '') || ' ' || COALESCE(u.""LastName"", '')) ILIKE ('%' || params.q || '%') OR (COALESCE(u.""LastName"", '') || ' ' || COALESCE(u.""FirstName"", '')) ILIKE ('%' || params.q || '%'))
              OR
              (u.""LastName""  IS NOT NULL AND u.""LastName""  ILIKE ('%' || params.q || '%'))
          ))
      )

      -- city filter
      AND (
          params.city IS NULL OR params.city = '' OR
          (u.""City"" IS NOT NULL AND u.""City"" ILIKE ('%' || params.city || '%'))
      )

      -- jobTitle filter
      AND (
          params.job IS NULL OR params.job = '' OR
          (u.""JobTitle"" IS NOT NULL AND u.""JobTitle"" ILIKE ('%' || params.job || '%'))
      )

      -- age filter
      AND (
          params.min_bd IS NULL OR (u.""BirthDate"" IS NOT NULL AND u.""BirthDate"" >= params.min_bd)
      )
      AND (
          params.max_bd IS NULL OR (u.""BirthDate"" IS NOT NULL AND u.""BirthDate"" <= params.max_bd)
      )

      -- hobbies filter (Q1)
      AND (
          array_length(params.hobby, 1) IS NULL OR array_length(params.hobby, 1) = 0 OR
          EXISTS (
              SELECT 1
              FROM ""OnboardingAnswers"" oa
              WHERE oa.""UserId"" = u.""Id""
                AND oa.""QuestionId"" = 1
                AND oa.""SelectedOptionIds"" && params.hobby
          )
      )
)
SELECT
    ""Id"",
    ""OverlapWeight"",
    ""OverlapCount"",
    ""HitsPrimary"",
    qh,
    hp
FROM cand_filtered
ORDER BY qh DESC, hp DESC, ""OverlapWeight"" DESC, ""OverlapCount"" DESC, ""Id"" DESC
LIMIT {count};
")
                .AsNoTracking()
                .ToListAsync();
        }
        else
        {
            ranked = await _context.Set<CandidateRankRowWithKeys>()
                .FromSqlInterpolated($@"
WITH params AS (
    SELECT
        {city}::text         AS city,
        {jobTitle}::text     AS job,
        {qNorm}::text        AS q,
        {minBirthDate}::date AS min_bd,
        {maxBirthDate}::date AS max_bd,
        {hobbyArr}::int[]    AS hobby,

        {cur.Qh}::int                  AS cur_qh,
        {cur.Hp}::int                  AS cur_hp,
        {cur.OverlapWeight}::double precision AS cur_w,
        {cur.OverlapCount}::int        AS cur_cnt,
        {cur.Id}::text                 AS cur_id
),
my AS (
    SELECT uc.""ClusterId"", uc.""Score"", uc.""IsPrimary""
    FROM ""UserClusters"" uc
    WHERE uc.""UserId"" = {currentUser.Id}
      AND uc.""ClusterId"" = ANY ({myClusterIds})
),
cand_cluster AS (
    SELECT uc.""UserId"" AS ""Id"",
           COUNT(*)::int AS ""OverlapCount"",
           SUM(LEAST(uc.""Score"", my.""Score""))::double precision AS ""OverlapWeight"",
           BOOL_OR(my.""IsPrimary"") AS ""HitsPrimary""
    FROM ""UserClusters"" uc
    JOIN my ON my.""ClusterId"" = uc.""ClusterId""
    WHERE uc.""UserId"" <> {currentUser.Id}
    GROUP BY uc.""UserId""
),
cand_filtered AS (
    SELECT
        u.""Id"" AS ""Id"",
        COALESCE(cc.""OverlapWeight"", 0)::double precision AS ""OverlapWeight"",
        COALESCE(cc.""OverlapCount"", 0)::int AS ""OverlapCount"",
        COALESCE(cc.""HitsPrimary"", FALSE) AS ""HitsPrimary"",
        (CASE WHEN COALESCE(cc.""HitsPrimary"", FALSE) THEN 1 ELSE 0 END) AS hp,

        (CASE
            WHEN params.q IS NULL OR params.q = '' THEN 0
            WHEN LEFT(params.q, 1) = '@' THEN
                CASE WHEN u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%') THEN 1 ELSE 0 END
            ELSE
                CASE WHEN
                    ((COALESCE(u.""FirstName"", '') || ' ' || COALESCE(u.""LastName"", '')) ILIKE ('%' || params.q || '%') OR (COALESCE(u.""LastName"", '') || ' ' || COALESCE(u.""FirstName"", '')) ILIKE ('%' || params.q || '%'))
                    OR
                    (u.""LastName""  IS NOT NULL AND u.""LastName""  ILIKE ('%' || params.q || '%'))
                THEN 1 ELSE 0 END
         END) AS qh

    FROM ""AspNetUsers"" u
    LEFT JOIN cand_cluster cc ON u.""Id"" = cc.""Id""
    CROSS JOIN params
    WHERE u.""Id"" <> {currentUser.Id}
      AND NOT EXISTS (
          SELECT 1 FROM ""UserBlocks"" b
          WHERE (b.""BlockerId"" = {currentUser.Id} AND b.""BlockedId"" = u.""Id"")
             OR (b.""BlockerId"" = u.""Id"" AND b.""BlockedId"" = {currentUser.Id})
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {currentUser.Id}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = TRUE
      )
      AND (
          params.q IS NULL OR params.q = '' OR
          (LEFT(params.q, 1) = '@' AND u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%')) OR
          (LEFT(params.q, 1) <> '@' AND (
              ((COALESCE(u.""FirstName"", '') || ' ' || COALESCE(u.""LastName"", '')) ILIKE ('%' || params.q || '%') OR (COALESCE(u.""LastName"", '') || ' ' || COALESCE(u.""FirstName"", '')) ILIKE ('%' || params.q || '%'))
              OR
              (u.""LastName""  IS NOT NULL AND u.""LastName""  ILIKE ('%' || params.q || '%'))
          ))
      )

      AND (
          params.city IS NULL OR params.city = '' OR
          (u.""City"" IS NOT NULL AND u.""City"" ILIKE ('%' || params.city || '%'))
      )
      AND (
          params.job IS NULL OR params.job = '' OR
          (u.""JobTitle"" IS NOT NULL AND u.""JobTitle"" ILIKE ('%' || params.job || '%'))
      )
      AND (
          params.min_bd IS NULL OR (u.""BirthDate"" IS NOT NULL AND u.""BirthDate"" >= params.min_bd)
      )
      AND (
          params.max_bd IS NULL OR (u.""BirthDate"" IS NOT NULL AND u.""BirthDate"" <= params.max_bd)
      )
      AND (
          array_length(params.hobby, 1) IS NULL OR array_length(params.hobby, 1) = 0 OR
          EXISTS (
              SELECT 1
              FROM ""OnboardingAnswers"" oa
              WHERE oa.""UserId"" = u.""Id""
                AND oa.""QuestionId"" = 1
                AND oa.""SelectedOptionIds"" && params.hobby
          )
      )
)
SELECT
    ""Id"",
    ""OverlapWeight"",
    ""OverlapCount"",
    ""HitsPrimary"",
    qh,
    hp
FROM cand_filtered
CROSS JOIN params
WHERE
    (qh, hp, ""OverlapWeight"", ""OverlapCount"", ""Id"")
    <
    (params.cur_qh, params.cur_hp, params.cur_w, params.cur_cnt, params.cur_id)
ORDER BY qh DESC, hp DESC, ""OverlapWeight"" DESC, ""OverlapCount"" DESC, ""Id"" DESC
LIMIT {count};
")
                .AsNoTracking()
                .ToListAsync();
        }

        if (ranked.Count == 0)
            return Ok(new { items = Array.Empty<object>(), nextCursor = (string?)null });

        var ids = ranked.Select(r => r.Id).ToArray();

        var currentAnswers = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == currentUser.Id)
            .ToDictionaryAsync(a => a.QuestionId, a => a.SelectedOptionIds ?? Array.Empty<int>());

        var answers = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(a => ids.Contains(a.UserId) && a.QuestionId >= 1 && a.QuestionId <= 7)
            .Select(a => new { a.UserId, a.QuestionId, a.SelectedOptionIds })
            .ToListAsync();

        var answersByUser = answers
            .GroupBy(a => a.UserId)
            .ToDictionary(
                g => g.Key,
                g => g.ToDictionary(x => x.QuestionId, x => x.SelectedOptionIds ?? Array.Empty<int>())
            );

        var likes = ids.Length == 0
            ? new List<Like>()
            : await _context.Likes
                .AsNoTracking()
                .Where(l =>
                    !l.IsDislike &&
                    ((l.FromUserId == currentUser.Id && ids.Contains(l.ToUserId)) ||
                     (l.ToUserId == currentUser.Id && ids.Contains(l.FromUserId))))
                .ToListAsync();

        var likeSet = likes
            .Select(l => (From: l.FromUserId, To: l.ToUserId))
            .ToHashSet();

        // 7) Догружаем профили
        var rawItems = await _context.Users
            .AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new
            {
                u.Id,
                u.Nickname,
                u.FirstName,
                u.LastName,
                u.Bio,
                u.City,
                u.JobTitle,
                u.BirthDate,
                AvatarUrl = u.AvatarUrl ?? "/avatars/default-avatar.jpg"
            })
            .ToListAsync();

        var dict = rawItems.ToDictionary(x => x.Id);

        var avatarCounts = await _context.UserAvatars
            .AsNoTracking()
            .Where(a => ids.Contains(a.UserId))
            .GroupBy(a => a.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count);

        var myFriendIds = await _context.Friendships
            .AsNoTracking()
            .Where(f => f.UserId1 == currentUser.Id || f.UserId2 == currentUser.Id)
            .Select(f => f.UserId1 == currentUser.Id ? f.UserId2 : f.UserId1)
            .ToListAsync();

        var myFriendSet = new HashSet<string>(myFriendIds, StringComparer.Ordinal);
        var mutualCounts = new Dictionary<string, int>(StringComparer.Ordinal);

        if (myFriendSet.Count > 0 && ids.Length > 0)
        {
            var idSet = new HashSet<string>(ids, StringComparer.Ordinal);
            var candidateFriendships = await _context.Friendships
                .AsNoTracking()
                .Where(f => ids.Contains(f.UserId1) || ids.Contains(f.UserId2))
                .Select(f => new { f.UserId1, f.UserId2 })
                .ToListAsync();

            foreach (var f in candidateFriendships)
            {
                if (idSet.Contains(f.UserId1) && myFriendSet.Contains(f.UserId2))
                {
                    mutualCounts.TryGetValue(f.UserId1, out var mutualCount);
                    mutualCounts[f.UserId1] = mutualCount + 1;
                }

                if (idSet.Contains(f.UserId2) && myFriendSet.Contains(f.UserId1))
                {
                    mutualCounts.TryGetValue(f.UserId2, out var mutualCount);
                    mutualCounts[f.UserId2] = mutualCount + 1;
                }
            }
        }

        // 8) Собираем items и сортируем по совпадению
        var items = new List<(double Score, object Item)>(ranked.Count);

        foreach (var r in ranked)
        {
            if (!dict.TryGetValue(r.Id, out var u))
                continue;

            answersByUser.TryGetValue(r.Id, out var candAnswers);
            candAnswers ??= new Dictionary<int, int[]>();

            var scorePercent = CalculateMatchScore(currentAnswers, candAnswers) * 100.0;

            var answersInfo = BuildMatchingAnswersInfo(currentAnswers, candAnswers);

            var likedByMe = likeSet.Contains((currentUser.Id, r.Id));
            var likedMe = likeSet.Contains((r.Id, currentUser.Id));

            avatarCounts.TryGetValue(r.Id, out var photosCount);
            mutualCounts.TryGetValue(r.Id, out var mutualFriendsCount);

            items.Add((scorePercent, new
            {
                u.Id,
                u.Nickname,
                u.FirstName,
                u.LastName,
                u.Bio,
                u.City,
                u.JobTitle,
                Age = CalculateAge(u.BirthDate),
                u.AvatarUrl,
                FriendsCount = mutualFriendsCount,
                PhotosCount = photosCount,
                Answers = answersInfo,
                isLikedByMe = likedByMe,
                likedByMe = likedByMe,
                isMutual = likedByMe && likedMe,
                ClusterRank = new
                {
                    qHit = r.qh == 1,
                    hitsPrimary = r.HitsPrimary,
                    overlapWeight = Math.Round(r.OverlapWeight, 4),
                    overlapCount = r.OverlapCount
                }
            }));
        }

        var orderedItems = items
            .OrderByDescending(x => x.Score)
            .Select(x => x.Item)
            .ToList();

        // 9) nextCursor (берем qh/hp из последней строки)
        var last = ranked.Last();
        var nextCursor = EncodeCursor(new FeedCursorDto
        {
            Qh = last.qh,
            Hp = last.hp,
            OverlapWeight = last.OverlapWeight,
            OverlapCount = last.OverlapCount,
            Id = last.Id
        });

        return Ok(new
        {
            items = orderedItems,
            nextCursor
        });
    }

    // ───────── helpers ─────────

    private sealed class BatchSessionState
    {
        public List<string> SeenIds { get; set; } = new();
    }

    private async Task<List<string>> RecycleRecentProfileViewsAsync(
        string viewerId,
        double ratio = 0.7)
    {
        if (string.IsNullOrWhiteSpace(viewerId))
            return new List<string>();

        var totalCount = await _context.ProfileViews
            .AsNoTracking()
            .Where(v => v.ViewerId == viewerId)
            .CountAsync();

        if (totalCount <= 0)
            return new List<string>();

        var removeCount = Math.Clamp((int)Math.Ceiling(totalCount * ratio), 1, totalCount);

        var recentViews = await _context.ProfileViews
            .AsNoTracking()
            .Where(v => v.ViewerId == viewerId)
            .OrderBy(v => v.ViewedAt)
            .ThenBy(v => v.Id)
            .Take(removeCount)
            .Select(v => new { v.Id, v.ViewedId })
            .ToListAsync();

        if (recentViews.Count == 0)
            return new List<string>();

        var rowIds = recentViews.Select(v => v.Id).ToArray();
        await _context.ProfileViews
            .Where(v => rowIds.Contains(v.Id))
            .ExecuteDeleteAsync();

        return recentViews
            .Select(v => v.ViewedId)
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();
    }

    private async Task<(string SessionId, HashSet<string> SeenIds)> GetOrCreateBatchSessionAsync(
        string? sessionId,
        string userId)
    {
        var actualSessionId = string.IsNullOrWhiteSpace(sessionId)
            ? Guid.NewGuid().ToString("N")
            : sessionId.Trim();

        var cacheKey = BuildBatchSessionKey(userId, actualSessionId);
        var payload = await _cache.GetStringAsync(cacheKey);

        var seen = new HashSet<string>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(payload))
        {
            try
            {
                var state = JsonSerializer.Deserialize<BatchSessionState>(payload);
                if (state?.SeenIds != null)
                    seen = new HashSet<string>(state.SeenIds, StringComparer.Ordinal);
            }
            catch
            {
                seen = new HashSet<string>(StringComparer.Ordinal);
            }
        }

        return (actualSessionId, seen);
    }

    private async Task SaveBatchSessionAsync(
        string sessionId,
        string userId,
        HashSet<string> seenIds)
    {
        var cacheKey = BuildBatchSessionKey(userId, sessionId);
        var state = new BatchSessionState { SeenIds = seenIds.ToList() };
        var payload = JsonSerializer.Serialize(state);

        await _cache.SetStringAsync(
            cacheKey,
            payload,
            new DistributedCacheEntryOptions
            {
                SlidingExpiration = BatchSessionTtl,
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6)
            });
    }

    private static string BuildBatchSessionKey(string userId, string sessionId)
        => $"match:batch:{userId}:{sessionId}";

    private async Task RemoveFromBatchSessionAsync(
        string? sessionId,
        string userId,
        string viewedId)
    {
        if (string.IsNullOrWhiteSpace(sessionId) || string.IsNullOrWhiteSpace(viewedId))
            return;

        var cacheKey = BuildBatchSessionKey(userId, sessionId.Trim());
        var payload = await _cache.GetStringAsync(cacheKey);
        if (string.IsNullOrWhiteSpace(payload))
            return;

        BatchSessionState? state = null;
        try
        {
            state = JsonSerializer.Deserialize<BatchSessionState>(payload);
        }
        catch
        {
            return;
        }

        if (state?.SeenIds == null || state.SeenIds.Count == 0)
            return;

        if (!state.SeenIds.Remove(viewedId))
            return;

        var updated = JsonSerializer.Serialize(state);
        await _cache.SetStringAsync(
            cacheKey,
            updated,
            new DistributedCacheEntryOptions
            {
                SlidingExpiration = BatchSessionTtl,
                AbsoluteExpirationRelativeToNow = TimeSpan.FromHours(6)
            });
    }

    private async Task<HashSet<string>> GetBlockedUserIdsAsync(string userId)
    {
        var ids = await _context.UserBlocks
            .AsNoTracking()
            .Where(b => b.BlockerId == userId || b.BlockedId == userId)
            .Select(b => b.BlockerId == userId ? b.BlockedId : b.BlockerId)
            .ToListAsync();

        return new HashSet<string>(ids, StringComparer.Ordinal);
    }

    private Task<bool> IsBlockedAsync(string userId, string otherUserId)
        => _context.UserBlocks
            .AsNoTracking()
            .AnyAsync(b =>
                (b.BlockerId == userId && b.BlockedId == otherUserId) ||
                (b.BlockerId == otherUserId && b.BlockedId == userId));

    private static List<int> ParseIntList(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return new List<int>();

        return raw
            .Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(s => s.Trim())
            .Where(s => int.TryParse(s, out _))
            .Select(int.Parse)
            .Distinct()
            .ToList();
    }

    private static string EncodeCursor(FeedCursorDto dto)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(dto);
        var bytes = System.Text.Encoding.UTF8.GetBytes(json);

        // URL-safe base64
        return Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static FeedCursorDto DecodeCursor(string cursor)
    {
        var padded = cursor
            .Replace('-', '+')
            .Replace('_', '/');

        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        var json = System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(padded));

        return System.Text.Json.JsonSerializer.Deserialize<FeedCursorDto>(json)
            ?? throw new InvalidOperationException("Invalid cursor payload");
    }

    private static int? CalculateAge(DateOnly? birthDate)
    {
        if (!birthDate.HasValue) return null;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var age = today.Year - birthDate.Value.Year;

        if (birthDate.Value.Month > today.Month ||
            (birthDate.Value.Month == today.Month && birthDate.Value.Day > today.Day))
            age--;

        return age;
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
    private void LogDiag(string message, params object[] args)
    {
        _logger.LogWarning("[MATCH-DIAG] " + message, args);
    }

}

public class ViewedDto
{
    public string UserId { get; set; } = string.Empty;
}
