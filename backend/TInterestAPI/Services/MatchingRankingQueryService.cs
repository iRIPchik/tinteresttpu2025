using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

namespace TInterestAPI.Services;

public enum MatchingRankingMode
{
    Batch = 0,
    Feed = 1
}

public sealed record MatchingRankingCursor(
    int QueryHit,
    int PrimaryHit,
    double OverlapWeight,
    int OverlapCount,
    string Id);

public sealed record MatchingRankingRequest(
    string CurrentUserId,
    IReadOnlyCollection<int> MyClusterIds,
    MatchingRankingMode Mode,
    int Limit,
    IReadOnlyCollection<string>? ExcludeIds = null,
    DateTime? ViewedSince = null,
    string? City = null,
    DateOnly? MinBirthDate = null,
    DateOnly? MaxBirthDate = null,
    IReadOnlyCollection<int>? HobbyIds = null,
    string? JobTitle = null,
    string? Search = null,
    MatchingRankingCursor? Cursor = null);

/// <summary>
/// Shared SQL ranking path for batch and feed matching.
/// Endpoint-specific behavior is expressed as parameters so the cluster aggregation,
/// candidate filtering and keyset pagination cannot drift between endpoints.
/// </summary>
public sealed class MatchingRankingQueryService
{
    private readonly AppDbContext _context;

    public MatchingRankingQueryService(AppDbContext context)
    {
        _context = context;
    }

    public async Task<List<CandidateRankRowWithKeys>> RankAsync(
        MatchingRankingRequest request,
        CancellationToken cancellationToken = default)
        => request.Mode == MatchingRankingMode.Batch
            ? await RankBatchAsync(request, cancellationToken)
            : await RankFeedAsync(request, cancellationToken);

    private async Task<List<CandidateRankRowWithKeys>> RankBatchAsync(
        MatchingRankingRequest request,
        CancellationToken cancellationToken)
    {
        var excludeIds = request.ExcludeIds?.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray()
            ?? Array.Empty<string>();
        var cursor = request.Cursor;

        var rows = await _context.Set<CandidateRankRow>()
            .FromSqlInterpolated($@"
WITH params AS (
    SELECT
        {(cursor is null ? null : (cursor.PrimaryHit > 0 ? 1 : 0))}::int AS cur_hp,
        {cursor?.OverlapWeight}::double precision AS cur_w,
        {cursor?.OverlapCount}::int AS cur_cnt,
        {cursor?.Id}::text AS cur_id
),
my AS (
    SELECT uc.""ClusterId"", uc.""Score"", uc.""IsPrimary""
    FROM ""UserClusters"" uc
    WHERE uc.""UserId"" = {request.CurrentUserId}
      AND uc.""ClusterId"" = ANY ({request.MyClusterIds.ToArray()})
),
cand_cluster AS (
    SELECT uc.""UserId"" AS ""Id"",
           COUNT(*)::int AS ""OverlapCount"",
           SUM(LEAST(uc.""Score"", my.""Score""))::double precision AS ""OverlapWeight"",
           BOOL_OR(my.""IsPrimary"") AS ""HitsPrimary""
    FROM ""UserClusters"" uc
    JOIN my ON my.""ClusterId"" = uc.""ClusterId""
    WHERE uc.""UserId"" <> {request.CurrentUserId}
    GROUP BY uc.""UserId""
),
cand_rank AS (
    SELECT u.""Id"" AS ""Id"",
           COALESCE(cc.""OverlapWeight"", 0)::double precision AS ""OverlapWeight"",
           COALESCE(cc.""OverlapCount"", 0)::int AS ""OverlapCount"",
           COALESCE(cc.""HitsPrimary"", FALSE) AS ""HitsPrimary""
    FROM ""AspNetUsers"" u
    LEFT JOIN cand_cluster cc ON u.""Id"" = cc.""Id""
    CROSS JOIN params
    WHERE u.""IsOnboardingCompleted"" = TRUE
      AND u.""Id"" <> {request.CurrentUserId}
      AND (COALESCE(cardinality({excludeIds}::text[]), 0) = 0 OR NOT (u.""Id"" = ANY ({excludeIds}::text[])))
      AND NOT EXISTS (
          SELECT 1 FROM ""ProfileViews"" p
          WHERE p.""ViewerId"" = {request.CurrentUserId}
            AND p.""ViewedAt"" >= {request.ViewedSince}
            AND p.""ViewedId"" = u.""Id""
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {request.CurrentUserId}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = FALSE
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""Likes"" l
          WHERE l.""FromUserId"" = {request.CurrentUserId}
            AND l.""ToUserId"" = u.""Id""
            AND l.""IsDislike"" = TRUE
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""UserBlocks"" b
          WHERE (b.""BlockerId"" = {request.CurrentUserId} AND b.""BlockedId"" = u.""Id"")
             OR (b.""BlockerId"" = u.""Id"" AND b.""BlockedId"" = {request.CurrentUserId})
      )
      AND (
          params.cur_id IS NULL OR
          (
              CASE WHEN COALESCE(cc.""HitsPrimary"", FALSE) THEN 1 ELSE 0 END < params.cur_hp
              OR (
                  CASE WHEN COALESCE(cc.""HitsPrimary"", FALSE) THEN 1 ELSE 0 END = params.cur_hp
                  AND COALESCE(cc.""OverlapWeight"", 0)::double precision < params.cur_w
              )
              OR (
                  CASE WHEN COALESCE(cc.""HitsPrimary"", FALSE) THEN 1 ELSE 0 END = params.cur_hp
                  AND COALESCE(cc.""OverlapWeight"", 0)::double precision = params.cur_w
                  AND COALESCE(cc.""OverlapCount"", 0)::int < params.cur_cnt
              )
              OR (
                  CASE WHEN COALESCE(cc.""HitsPrimary"", FALSE) THEN 1 ELSE 0 END = params.cur_hp
                  AND COALESCE(cc.""OverlapWeight"", 0)::double precision = params.cur_w
                  AND COALESCE(cc.""OverlapCount"", 0)::int = params.cur_cnt
                  AND u.""Id"" > params.cur_id
              )
          )
      )
)
SELECT ""Id"", ""OverlapWeight"", ""OverlapCount"", ""HitsPrimary""
FROM cand_rank
CROSS JOIN params
ORDER BY ""HitsPrimary"" DESC, ""OverlapWeight"" DESC, ""OverlapCount"" DESC, ""Id""
LIMIT {request.Limit};
")
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        return rows.Select(row => new CandidateRankRowWithKeys
        {
            Id = row.Id,
            OverlapWeight = row.OverlapWeight,
            OverlapCount = row.OverlapCount,
            HitsPrimary = row.HitsPrimary,
            qh = 0,
            hp = row.HitsPrimary ? 1 : 0
        }).ToList();
    }

    private async Task<List<CandidateRankRowWithKeys>> RankFeedAsync(
        MatchingRankingRequest request,
        CancellationToken cancellationToken)
    {
        var excludeIds = request.ExcludeIds?.Where(id => !string.IsNullOrWhiteSpace(id)).Distinct(StringComparer.Ordinal).ToArray()
            ?? Array.Empty<string>();
        var hobbyIds = request.HobbyIds?.Distinct().ToArray() ?? Array.Empty<int>();
        var hasCursor = request.Cursor is not null;
        var cursor = request.Cursor;

        return await _context.Set<CandidateRankRowWithKeys>()
            .FromSqlInterpolated($@"
WITH params AS (
    SELECT
        {request.CurrentUserId}::text AS current_user_id,
        {request.MyClusterIds.ToArray()}::int[] AS my_cluster_ids,
        {excludeIds}::text[] AS exclude_ids,
        {request.ViewedSince}::timestamptz AS viewed_since,
        {request.City}::text AS city,
        {request.JobTitle}::text AS job_title,
        {request.MinBirthDate}::date AS min_bd,
        {request.MaxBirthDate}::date AS max_bd,
        {hobbyIds}::int[] AS hobby,
        {request.Search}::text AS search_text,
        {(int)request.Mode}::int AS mode,
        {(hasCursor ? 1 : 0)}::int AS has_cursor,
        {cursor?.QueryHit}::int AS cur_qh,
        {cursor?.PrimaryHit}::int AS cur_hp,
        {cursor?.OverlapWeight}::double precision AS cur_w,
        {cursor?.OverlapCount}::int AS cur_cnt,
        {cursor?.Id}::text AS cur_id
),
my AS (
    SELECT uc.""ClusterId"", uc.""Score"", uc.""IsPrimary""
    FROM ""UserClusters"" uc
    CROSS JOIN params
    WHERE uc.""UserId"" = params.current_user_id
      AND uc.""ClusterId"" = ANY (params.my_cluster_ids)
),
cand_cluster AS (
    SELECT uc.""UserId"" AS ""Id"",
           COUNT(*)::int AS ""OverlapCount"",
           SUM(LEAST(uc.""Score"", my.""Score""))::double precision AS ""OverlapWeight"",
           BOOL_OR(my.""IsPrimary"") AS ""HitsPrimary""
    FROM ""UserClusters"" uc
    JOIN my ON my.""ClusterId"" = uc.""ClusterId""
    CROSS JOIN params
    WHERE uc.""UserId"" <> params.current_user_id
    GROUP BY uc.""UserId""
),
cand_filtered AS (
    SELECT
        u.""Id"" AS ""Id"",
        COALESCE(cc.""OverlapWeight"", 0)::double precision AS ""OverlapWeight"",
        COALESCE(cc.""OverlapCount"", 0)::int AS ""OverlapCount"",
        COALESCE(cc.""HitsPrimary"", FALSE) AS ""HitsPrimary"",
        CASE WHEN COALESCE(cc.""HitsPrimary"", FALSE) THEN 1 ELSE 0 END AS hp,
        CASE
            WHEN params.mode = 0 OR params.search_text IS NULL OR params.search_text = '' THEN 0
            WHEN LEFT(params.search_text, 1) = '@' THEN
                CASE WHEN u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.search_text || '%') THEN 1 ELSE 0 END
            ELSE
                CASE WHEN
                    ((COALESCE(u.""FirstName"", '') || ' ' || COALESCE(u.""LastName"", '')) ILIKE ('%' || params.search_text || '%') OR
                     (COALESCE(u.""LastName"", '') || ' ' || COALESCE(u.""FirstName"", '')) ILIKE ('%' || params.search_text || '%') OR
                     (u.""LastName"" IS NOT NULL AND u.""LastName"" ILIKE ('%' || params.search_text || '%')))
                THEN 1 ELSE 0 END
        END AS qh
    FROM ""AspNetUsers"" u
    CROSS JOIN params
    LEFT JOIN cand_cluster cc ON u.""Id"" = cc.""Id""
    WHERE u.""Id"" <> params.current_user_id
      AND u.""IsOnboardingCompleted"" = TRUE
      AND (COALESCE(cardinality(params.exclude_ids), 0) = 0 OR NOT (u.""Id"" = ANY (params.exclude_ids)))
      AND (
          params.mode = 1 OR NOT EXISTS (
              SELECT 1 FROM ""ProfileViews"" p
              WHERE p.""ViewerId"" = params.current_user_id
                AND p.""ViewedAt"" >= params.viewed_since
                AND p.""ViewedId"" = u.""Id""
          )
      )
      AND (
          params.mode = 1 OR NOT EXISTS (
              SELECT 1 FROM ""Likes"" l
              WHERE l.""FromUserId"" = params.current_user_id
                AND l.""ToUserId"" = u.""Id""
                AND l.""IsDislike"" = FALSE
          )
      )
      AND (
          NOT EXISTS (
              SELECT 1 FROM ""Likes"" l
              WHERE l.""FromUserId"" = params.current_user_id
                AND l.""ToUserId"" = u.""Id""
                AND l.""IsDislike"" = TRUE
          )
      )
      AND NOT EXISTS (
          SELECT 1 FROM ""UserBlocks"" b
          WHERE (b.""BlockerId"" = params.current_user_id AND b.""BlockedId"" = u.""Id"")
             OR (b.""BlockerId"" = u.""Id"" AND b.""BlockedId"" = params.current_user_id)
      )
      AND (
          params.mode = 0 OR params.search_text IS NULL OR params.search_text = '' OR
          (LEFT(params.search_text, 1) = '@' AND u.""Nickname"" IS NOT NULL AND u.""Nickname"" ILIKE ('%' || params.search_text || '%')) OR
          (LEFT(params.search_text, 1) <> '@' AND (
              (COALESCE(u.""FirstName"", '') || ' ' || COALESCE(u.""LastName"", '')) ILIKE ('%' || params.search_text || '%') OR
              (COALESCE(u.""LastName"", '') || ' ' || COALESCE(u.""FirstName"", '')) ILIKE ('%' || params.search_text || '%') OR
              (u.""LastName"" IS NOT NULL AND u.""LastName"" ILIKE ('%' || params.search_text || '%'))
          ))
      )
      AND (params.mode = 0 OR params.city IS NULL OR params.city = '' OR
           (u.""City"" IS NOT NULL AND u.""City"" ILIKE ('%' || params.city || '%')))
      AND (params.mode = 0 OR params.job_title IS NULL OR params.job_title = '' OR
           (u.""JobTitle"" IS NOT NULL AND u.""JobTitle"" ILIKE ('%' || params.job_title || '%')))
      AND (params.mode = 0 OR params.min_bd IS NULL OR
           (u.""BirthDate"" IS NOT NULL AND u.""BirthDate"" >= params.min_bd))
      AND (params.mode = 0 OR params.max_bd IS NULL OR
           (u.""BirthDate"" IS NOT NULL AND u.""BirthDate"" <= params.max_bd))
      AND (params.mode = 0 OR COALESCE(cardinality(params.hobby), 0) = 0 OR EXISTS (
          SELECT 1 FROM ""OnboardingAnswers"" oa
          WHERE oa.""UserId"" = u.""Id""
            AND oa.""QuestionId"" = 1
            AND oa.""SelectedOptionIds"" && params.hobby
      ))
)
SELECT ""Id"", ""OverlapWeight"", ""OverlapCount"", ""HitsPrimary"", qh, hp
FROM cand_filtered
CROSS JOIN params
WHERE params.has_cursor = 0
   OR (params.mode = 0 AND (
       hp < params.cur_hp OR
       (hp = params.cur_hp AND ""OverlapWeight"" < params.cur_w) OR
       (hp = params.cur_hp AND ""OverlapWeight"" = params.cur_w AND ""OverlapCount"" < params.cur_cnt) OR
       (hp = params.cur_hp AND ""OverlapWeight"" = params.cur_w AND ""OverlapCount"" = params.cur_cnt AND ""Id"" > params.cur_id)
   ))
   OR (params.mode = 1 AND (qh, hp, ""OverlapWeight"", ""OverlapCount"", ""Id"") <
       (params.cur_qh, params.cur_hp, params.cur_w, params.cur_cnt, params.cur_id))
ORDER BY
    CASE WHEN params.mode = 1 THEN qh ELSE 0 END DESC,
    hp DESC,
    ""OverlapWeight"" DESC,
    ""OverlapCount"" DESC,
    CASE WHEN params.mode = 1 THEN ""Id"" END DESC,
    CASE WHEN params.mode = 0 THEN ""Id"" END ASC
LIMIT {request.Limit};
")
            .AsNoTracking()
            .ToListAsync(cancellationToken);
    }
}
