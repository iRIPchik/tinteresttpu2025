using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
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

    public MatchingController(
        UserManager<ApplicationUser> userManager,
        AppDbContext context,
        ILogger<MatchingController> logger)
    {
        _userManager = userManager;
        _context = context;
        _logger = logger;
    }

    // 1) Batch — пачка карточек
    [HttpGet("batch")]
    public async Task<IActionResult> GetBatch([FromQuery] int count = 30)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

        count = Math.Clamp(count, 1, 100);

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
                kv.Key, len, len == 0 ? "" : string.Join(",", kv.Value));
        }

        // 4 вопроса "стабильно на день" — только для предварительного фильтра в SQL (скоринг всё равно по всем 7)
        var pickedQ = PickQuestionsForToday(currentUser.Id);
        var pickedQuestions = pickedQ; // int[4]

        int[] a1 = currentAnswers.TryGetValue(pickedQ[0], out var t1) ? t1 : Array.Empty<int>();
        int[] a2 = currentAnswers.TryGetValue(pickedQ[1], out var t2) ? t2 : Array.Empty<int>();
        int[] a3 = currentAnswers.TryGetValue(pickedQ[2], out var t3) ? t3 : Array.Empty<int>();
        int[] a4 = currentAnswers.TryGetValue(pickedQ[3], out var t4) ? t4 : Array.Empty<int>();

        // Все выбранные опции по 4 вопросам в один массив — для оператора && в PostgreSQL
        var pickedOptions = a1.Concat(a2).Concat(a3).Concat(a4).Distinct().ToArray();
        if (pickedOptions.Length == 0)
            pickedOptions = new[] { -1 }; // чтобы && всегда false

        LogDiag("PickedQ: {Q1},{Q2},{Q3},{Q4}", pickedQ[0], pickedQ[1], pickedQ[2], pickedQ[3]);
        LogDiag("Picked options lengths: a1={A1}, a2={A2}, a3={A3}, a4={A4}",
            a1.Length, a2.Length, a3.Length, a4.Length);
        LogDiag("PickedOptions distinct count={Cnt} [{Vals}]",
            pickedOptions.Length, string.Join(",", pickedOptions));

        // Результаты
        var selected = new List<CandidateLite>(capacity: count);
        var selectedScores = new Dictionary<string, double>(capacity: count);

        int page = 0;
        int maxPages = 15;

        // Главный рычаг скорости: сколько кандидатов берём на страницу ранжирования
        int preselect = Math.Clamp(count * 12, 60, 200);

        // Диагностика исключений (опционально)
        var viewedExcluded = await _context.ProfileViews.AsNoTracking()
            .Where(v => v.ViewerId == currentUser.Id && v.ViewedAt >= cutoffDate)
            .Select(v => v.ViewedId)
            .Distinct()
            .CountAsync();

        var likedExcluded = await _context.Likes.AsNoTracking()
            .Where(l => l.FromUserId == currentUser.Id)
            .Select(l => l.ToUserId)
            .Distinct()
            .CountAsync();

        LogDiag("Excluded: viewedLast30d={ViewedCnt}, likedByMe={LikedCnt}", viewedExcluded, likedExcluded);

        while (selected.Count < count && page < maxPages)
        {
            var swTotal = Stopwatch.StartNew();
            var swRank = Stopwatch.StartNew();

            // 1) Rank: получаем Id кандидатов + RoughScore и overlap-метрики (быстрый этап на SQL)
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
           SUM(LEAST(uc.""Score"", my.""Score""))::real AS ""OverlapWeight"",
           BOOL_OR(my.""IsPrimary"") AS ""HitsPrimary""
    FROM ""UserClusters"" uc
    JOIN my ON my.""ClusterId"" = uc.""ClusterId""
    WHERE uc.""UserId"" <> {currentUser.Id}
    GROUP BY uc.""UserId""
),
cand_rank AS (
    SELECT (u.""Id"")::text as ""Id"",
           COUNT(DISTINCT oa.""QuestionId"")::int as ""RoughScore"",
           cc.""OverlapWeight"",
           cc.""OverlapCount"",
           cc.""HitsPrimary""
    FROM cand_cluster cc
    JOIN ""AspNetUsers"" u ON (u.""Id"")::text = cc.""Id""
    JOIN ""OnboardingAnswers"" oa ON oa.""UserId"" = (u.""Id"")::text
    WHERE u.""IsOnboardingCompleted"" = TRUE
      AND oa.""QuestionId"" = ANY ({pickedQuestions})
      AND oa.""SelectedOptionIds"" && {pickedOptions}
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
      )
    GROUP BY (u.""Id"")::text, cc.""OverlapWeight"", cc.""OverlapCount"", cc.""HitsPrimary""
    HAVING COUNT(DISTINCT oa.""QuestionId"") >= 1
)
SELECT ""Id"", ""RoughScore"", ""OverlapWeight"", ""OverlapCount"", ""HitsPrimary""
FROM cand_rank
ORDER BY ""HitsPrimary"" DESC, ""OverlapWeight"" DESC, ""RoughScore"" DESC, ""Id""
LIMIT {preselect} OFFSET {page * preselect};
")
                .AsNoTracking()
                .ToListAsync();

            swRank.Stop();

            LogDiag("SQL ranked returned: count={Cnt} (page={Page}, preselect={Preselect})",
                ranked.Count, page, preselect);

            if (ranked.Count > 0)
            {
                foreach (var r in ranked.Take(10))
                    LogDiag("RankRow: id={Id}, rough={Rough}, w={W}, overlapCnt={OC}, hitsPrimary={HP}",
                        r.Id, r.RoughScore, r.OverlapWeight, r.OverlapCount, r.HitsPrimary);
            }

            if (ranked.Count == 0)
                break;

            // 2) Догружаем ответы только для topN ранжированных, потом скорим только их.
            int answerLoadTopN = Math.Clamp(count * 4, 60, 140);

            // !!! ФИКС: гарантированно string[]
            var topIds = ranked
                .Select(r => r.Id)
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Take(answerLoadTopN)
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

            LogDiag("Answers loaded (topIds only): topN={TopN}, rows={Rows}, distinctUsers={Users}",
                topIds.Length, answers.Count, answersByUser.Count);

            // 3) Match: точный скоринг только по topIds (по всем 7 вопросам)
            var swMatch = Stopwatch.StartNew();

            double scoreMax = double.MinValue;
            double scoreSum = 0;
            int scored = 0;

            var passedIds = new List<string>(capacity: count);
            var passedScores = new Dictionary<string, double>(capacity: count);
            var topIdSet = topIds.ToHashSet();

            foreach (var r in ranked)
            {
                // Мы загрузили ответы только для topIds (первых N).
                // Как только пошли кандидаты вне topIds — выходим.
                if (!topIdSet.Contains(r.Id))
                    break;
                // Уже добавлен ранее (на прошлых страницах)
                if (selectedScores.ContainsKey(r.Id))
                    continue;

                answersByUser.TryGetValue(r.Id, out var candAnswers);
                candAnswers ??= new Dictionary<int, int[]>();

                // Сравнение по всем вопросам
                double scorePercent = CalculateMatchScore(
                        currentAnswers,
                        candAnswers,
                        logger: null,
                        contextTag: null)
                    * 100.0;

                scored++;
                scoreSum += scorePercent;
                if (scorePercent > scoreMax) scoreMax = scorePercent;

                if (scored <= 15)
                {
                    LogDiag("Score sample: cand={Id}, score={Score}, rough={Rough}, w={W}, hitsPrimary={HP}",
                        r.Id, Math.Round(scorePercent, 1), r.RoughScore, r.OverlapWeight, r.HitsPrimary);
                }

                if (scorePercent >= 30.0)
                {
                    passedIds.Add(r.Id);
                    passedScores[r.Id] = scorePercent;

                    if (passedIds.Count + selected.Count >= count)
                        break;
                }
            }

            swMatch.Stop();

            var scoreAvg = scored == 0 ? 0 : scoreSum / scored;

            LogDiag("Scoring summary page={Page}: scored={Scored}, passedThisPage={Passed}, selectedTotalBeforeLoad={Selected}, max={Max}, avg={Avg}",
                page, scored, passedIds.Count, selected.Count,
                scored == 0 ? 0 : Math.Round(scoreMax, 1),
                Math.Round(scoreAvg, 1));

            // 4) Load profiles: ТОЛЬКО для прошедших порог (и только сколько нужно)
            var swProfiles = Stopwatch.StartNew();

            if (passedIds.Count > 0)
            {
                int need = Math.Max(0, count - selected.Count);
                var finalIds = passedIds.Take(need).ToArray();

                var profiles = await _context.Users
                    .AsNoTracking()
                    .Where(u => finalIds.Contains(u.Id))
                    .Select(u => new CandidateLite
                    {
                        Id = u.Id,
                        FirstName = u.FirstName,
                        Nickname = u.Nickname,
                        Bio = u.Bio,
                        City = u.City,
                        JobTitle = u.JobTitle,
                        AvatarUrl = u.AvatarUrl,
                        Answers = new Dictionary<int, int[]>()
                    })
                    .ToListAsync();

                foreach (var p in profiles)
                {
                    // ответы для выдачи на клиент
                    if (answersByUser.TryGetValue(p.Id, out var ans))
                        p.Answers = ans;

                    // score фиксируем
                    if (passedScores.TryGetValue(p.Id, out var sc) && !selectedScores.ContainsKey(p.Id))
                        selectedScores[p.Id] = sc;
                }

                selected.AddRange(profiles);
            }

            swProfiles.Stop();
            swTotal.Stop();

            _logger.LogInformation(
                "GetBatch timings: total={TotalMs}ms, rank={RankMs}ms, loadAnswers={LoadMs}ms, match={MatchMs}ms, loadProfiles={ProfMs}ms, page={Page}, preselect={Preselect}, topN={TopN}, selectedTotal={SelectedTotal}",
                swTotal.ElapsedMilliseconds,
                swRank.ElapsedMilliseconds,
                swLoadAnswers.ElapsedMilliseconds,
                swMatch.ElapsedMilliseconds,
                swProfiles.ElapsedMilliseconds,
                page,
                preselect,
                topIds.Length,
                selected.Count
            );

            page++;
        }

        // 5) Лайки пачкой (только по выбранным)
        var targetIds = selected.Select(u => u.Id).ToList();

        var likes = targetIds.Count == 0
            ? new List<Like>()
            : await _context.Likes.AsNoTracking()
                .Where(l =>
                    (l.FromUserId == currentUser.Id && targetIds.Contains(l.ToUserId)) ||
                    (l.ToUserId == currentUser.Id && targetIds.Contains(l.FromUserId)))
                .ToListAsync();

        var likeSet = likes.Select(l => (From: l.FromUserId, To: l.ToUserId)).ToHashSet();

        // 6) Сбор карточек
        var result = selected
            .Select(u =>
            {
                selectedScores.TryGetValue(u.Id, out var scorePercent);
                return BuildProfileCardLite(currentUser, u, likeSet, scorePercent);
            })
            .OrderByDescending(c => (double)c.MatchPercentage)
            .ToList();

        return Ok(result);
    }


    // 2) Фронтенд сообщает просмотр
    [HttpPost("viewed")]
    public async Task<IActionResult> MarkAsViewed([FromBody] ViewedDto dto)
    {
        var currentUser = await _userManager.GetUserAsync(User);
        if (currentUser == null) return Unauthorized();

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

        // ответы текущего
        var currentAnswers = await _context.OnboardingAnswers
            .AsNoTracking()
            .Where(a => a.UserId == currentUser.Id)
            .ToDictionaryAsync(a => a.QuestionId, a => a.SelectedOptionIds);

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
            .Where(l => targetIds.Contains(l.ToUserId) || targetIds.Contains(l.FromUserId))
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

            result.Add(BuildProfileCard(currentUser, targetUser, likes, scorePercent));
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


    // ----------------- DTO / HELPERS -----------------

    private sealed class CandidateLite
    {
        public string Id { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string Nickname { get; set; } = string.Empty;
        public string? Bio { get; set; }
        public string? City { get; set; }
        public string? JobTitle { get; set; }
        public string? AvatarUrl { get; set; }
        public Dictionary<int, int[]> Answers { get; set; } = new();
    }

    private static int[] PickQuestionsForToday(string userId)
    {
        int seed = HashCode.Combine(userId, DateTime.UtcNow.Date);
        var rnd = new Random(seed);

        var all = Enumerable.Range(1, 7).ToList();
        for (int i = all.Count - 1; i > 0; i--)
        {
            int j = rnd.Next(i + 1);
            (all[i], all[j]) = (all[j], all[i]);
        }
        return all.Take(4).ToArray();
    }

    private dynamic BuildProfileCardLite(
        ApplicationUser currentUser,
        CandidateLite targetUser,
        HashSet<(string From, string To)> likeSet,
        double matchPercent)
    {
        bool likedByMe = likeSet.Contains((currentUser.Id, targetUser.Id));
        bool likedMe = likeSet.Contains((targetUser.Id, currentUser.Id));

        var answersInfo = targetUser.Answers
            .OrderBy(a => a.Key)
            .Select(a =>
            {
                var q = OnboardingData.Questions.First(x => x.Id == a.Key);
                return new
                {
                    QuestionId = a.Key,
                    Question = q.Text,
                    Selected = (a.Value ?? Array.Empty<int>())
                        .Select(id => q.Options.FirstOrDefault(o => o.Id == id)?.Text ?? $"#{id}")
                        .ToList()
                };
            })
            .ToList();

        return new
        {
            targetUser.Id,
            targetUser.FirstName,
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
        double matchPercent)
    {
        bool likedByMe = likePool.Any(l => l.FromUserId == currentUser.Id && l.ToUserId == targetUser.Id);
        bool likedMe = likePool.Any(l => l.FromUserId == targetUser.Id && l.ToUserId == currentUser.Id);

        var answersInfo =
            (targetUser.OnboardingAnswers ?? new List<OnboardingAnswer>())
                .OrderBy(a => a.QuestionId)
                .Select(a =>
                {
                    var q = OnboardingData.Questions.First(x => x.Id == a.QuestionId);
                    return new
                    {
                        a.QuestionId,
                        Question = q.Text,
                        Selected = (a.SelectedOptionIds ?? Array.Empty<int>())
                            .Select(id => q.Options.FirstOrDefault(o => o.Id == id)?.Text ?? $"#{id}")
                            .ToList()
                    };
                })
                .ToList();

        return new
        {
            targetUser.Id,
            targetUser.FirstName,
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

    /// <summary>
    /// Точный скоринг по 7 вопросам. Возвращает 0..1.
    /// ВАЖНО: если у кого-то пропущены ответы, score будет занижен из-за деления на TotalWeight.
    /// В логах выводятся обе нормы: fixed denom и used denom.
    /// </summary>
    private static double CalculateMatchScore(
        Dictionary<int, int[]> a1,
        Dictionary<int, int[]> a2,
        ILogger? logger = null,
        string? contextTag = null)
    {
        double weightedSum = 0.0;      // Σ(Mi * Wi)
        double usedWeightSum = 0.0;    // Σ(Wi) реально участвующих вопросов
        double skippedWeightSum = 0.0; // Σ(Wi) пропущенных вопросов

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

            if (!a2.TryGetValue(q, out var raw2) || raw2 is null || raw2.Length == 0)
            {
                skippedWeightSum += w;
                logger?.LogWarning("[MATCH]{Tag} Q{Q} SKIP: a2 missing/empty. Weight={W}", contextTag ?? "", q, w);
                continue;
            }

            var set1 = Normalize(raw1);
            var set2 = Normalize(raw2);

            if (set1.Length == 0 || set2.Length == 0)
            {
                skippedWeightSum += w;
                logger?.LogWarning("[MATCH]{Tag} Q{Q} SKIP: normalized empty. raw1=[{R1}] raw2=[{R2}] set1=[{S1}] set2=[{S2}] Weight={W}",
                    contextTag ?? "", q,
                    string.Join(",", raw1), string.Join(",", raw2),
                    string.Join(",", set1), string.Join(",", set2),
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
            usedWeightSum += w;

            logger?.LogInformation(
                "[MATCH]{Tag} Q{Q} raw1=[{R1}] raw2=[{R2}] set1=[{S1}] set2=[{S2}] otherId={Other} o1={O1} o2={O2} inter={Inter} union={Union} jac={Jac:F4} mi={Mi:F4} w={W:F2} contrib={Contrib:F4}",
                contextTag ?? "",
                q,
                string.Join(",", raw1), string.Join(",", raw2),
                string.Join(",", set1), string.Join(",", set2),
                otherId, o1, o2,
                inter, union, similarity, mi, w, contrib);
        }

        double scoreFixedDenom = weightedSum / OnboardingData.TotalWeight;
        double scoreUsedDenom = usedWeightSum > 0 ? (weightedSum / usedWeightSum) : 0.0;

        logger?.LogInformation(
            "[MATCH]{Tag} END weightedSum={Sum:F4} usedWeightSum={UsedW:F2} skippedWeightSum={SkipW:F2} scoreFixedDenom={S1:P1} scoreUsedDenom={S2:P1}",
            contextTag ?? "",
            weightedSum, usedWeightSum, skippedWeightSum,
            scoreFixedDenom, scoreUsedDenom);

        return scoreFixedDenom;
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
        0::int AS ""RoughScore"",
        cc.""OverlapWeight"",
        cc.""OverlapCount"",
        cc.""HitsPrimary"",
        (CASE WHEN cc.""HitsPrimary"" THEN 1 ELSE 0 END) AS hp,

        -- q НЕ фильтрует, а только повышает в выдаче (qh = 1/0)
        (CASE
            WHEN params.q IS NULL OR params.q = '' THEN 0
            WHEN LEFT(params.q, 1) = '@' THEN
                CASE WHEN u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%') THEN 1 ELSE 0 END
            ELSE
                CASE WHEN
                    (u.""FirstName"" IS NOT NULL AND u.""FirstName"" ILIKE ('%' || params.q || '%'))
                    OR
                    (u.""LastName""  IS NOT NULL AND u.""LastName""  ILIKE ('%' || params.q || '%'))
                THEN 1 ELSE 0 END
         END) AS qh

    FROM cand_cluster cc
    JOIN ""AspNetUsers"" u ON u.""Id"" = cc.""Id""
    CROSS JOIN params
    WHERE u.""IsOnboardingCompleted"" = TRUE
      AND (
          params.q IS NULL OR params.q = '' OR
          (LEFT(params.q, 1) = '@' AND u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%')) OR
          (LEFT(params.q, 1) <> '@' AND (
              (u.""FirstName"" IS NOT NULL AND u.""FirstName"" ILIKE ('%' || params.q || '%'))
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
    ""RoughScore"",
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
        0::int AS ""RoughScore"",
        cc.""OverlapWeight"",
        cc.""OverlapCount"",
        cc.""HitsPrimary"",
        (CASE WHEN cc.""HitsPrimary"" THEN 1 ELSE 0 END) AS hp,

        (CASE
            WHEN params.q IS NULL OR params.q = '' THEN 0
            WHEN LEFT(params.q, 1) = '@' THEN
                CASE WHEN u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%') THEN 1 ELSE 0 END
            ELSE
                CASE WHEN
                    (u.""FirstName"" IS NOT NULL AND u.""FirstName"" ILIKE ('%' || params.q || '%'))
                    OR
                    (u.""LastName""  IS NOT NULL AND u.""LastName""  ILIKE ('%' || params.q || '%'))
                THEN 1 ELSE 0 END
         END) AS qh

    FROM cand_cluster cc
    JOIN ""AspNetUsers"" u ON u.""Id"" = cc.""Id""
    CROSS JOIN params
    WHERE u.""IsOnboardingCompleted"" = TRUE
      AND (
          params.q IS NULL OR params.q = '' OR
          (LEFT(params.q, 1) = '@' AND u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.q || '%')) OR
          (LEFT(params.q, 1) <> '@' AND (
              (u.""FirstName"" IS NOT NULL AND u.""FirstName"" ILIKE ('%' || params.q || '%'))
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
    ""RoughScore"",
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

        // 8) Собираем items в порядке ranked (и считаем возраст)
        var items = ranked
            .Where(r => dict.ContainsKey(r.Id))
            .Select(r =>
            {
                var u = dict[r.Id];
                return new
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
                    ClusterRank = new
                    {
                        qHit = r.qh == 1,
                        hitsPrimary = r.HitsPrimary,
                        overlapWeight = Math.Round(r.OverlapWeight, 4),
                        overlapCount = r.OverlapCount
                    }
                };
            })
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
            items,
            nextCursor
        });
    }

    // ───────── helpers ─────────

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
