using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

namespace TInterestAPI.Controllers;

[ApiController]
[Route("api/internal/simulation/events")]
[RequestSizeLimit(256 * 1024)]
public sealed class SimulationEventsController(
    AppDbContext db,
    IConfiguration configuration) : ControllerBase
{
    private const int MaxBatchSize = 100;
    private static readonly HashSet<string> EventTypes =
        [
            "impression", "profile_view", "like", "dislike", "no_action", "error",
            "run_started", "run_completed", "match", "message_sent", "message_observed",
            "conversation_decision"
        ];

    [HttpPost]
    public async Task<IActionResult> Ingest(
        [FromBody] SimulationEventBatchRequest request,
        CancellationToken cancellationToken)
    {
        if (!configuration.GetValue("Sandbox:EventIngestionEnabled", false))
            return NotFound();

        var configuredKey = configuration["InternalAuth:ApiKey"];
        var providedKey = Request.Headers["X-Internal-Api-Key"].ToString();
        if (string.IsNullOrEmpty(configuredKey) || !FixedTimeEquals(configuredKey, providedKey))
            return Unauthorized();

        if (request.Events is null || request.Events.Count is < 1 or > MaxBatchSize)
            return BadRequest(new { error = $"events must contain 1..{MaxBatchSize} items" });

        var validationError = Validate(request.Events);
        if (validationError is not null)
            return BadRequest(new { error = validationError });

        var allowedAgents = (configuration["Sandbox:AllowedAgentIds"] ?? "")
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);
        if (allowedAgents.Count > 0 &&
            request.Events.Any(e => !allowedAgents.Contains(e.AgentId)))
            return BadRequest(new { error = "agent_id is not registered in the sandbox" });

        var eventIds = request.Events.Select(e => e.EventId).ToArray();
        if (eventIds.Distinct().Count() != eventIds.Length)
            return BadRequest(new { error = "event_id values must be unique within a batch" });

        var candidates = request.Events
            .Where(e => e.CandidateId is not null)
            .Select(e => e.CandidateId!)
            .Distinct()
            .ToArray();
        if (candidates.Length > 0)
        {
            var validCandidateIds = await db.Users.AsNoTracking()
                .Where(u => candidates.Contains(u.Id) &&
                            u.IsOnboardingCompleted &&
                            u.Email != null &&
                            EF.Functions.ILike(u.Email, "%@sandbox.invalid"))
                .Select(u => u.Id)
                .ToListAsync(cancellationToken);
            if (validCandidateIds.Count != candidates.Length)
                return BadRequest(new { error = "candidate_id must reference an onboarded sandbox account" });
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var created = 0;
        var duplicates = 0;
        var conflictIds = new List<Guid>();

        foreach (var input in request.Events)
        {
            var incoming = input.ToEntity();
            // Serialize writes for the same UUID before checking/inserting it. A hash collision
            // only causes harmless extra serialization; PostgreSQL still enforces the PK.
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT pg_advisory_xact_lock(hashtextextended({incoming.EventId.ToString()}, 0))",
                cancellationToken);

            var existing = await db.SimulationEvents.AsNoTracking()
                .SingleOrDefaultAsync(e => e.EventId == incoming.EventId, cancellationToken);
            if (existing is not null)
            {
                if (Equivalent(existing, incoming))
                    duplicates++;
                else
                    conflictIds.Add(incoming.EventId);
                continue;
            }

            if (incoming.ImpressionEventId is Guid impressionId)
            {
                var earlierInBatch = request.Events.Any(e =>
                    e.EventId == impressionId &&
                    e.EventType == "impression" &&
                    e.RunId == incoming.RunId &&
                    e.AgentId == incoming.AgentId &&
                    e.CandidateId == incoming.CandidateId &&
                    e.OccurredAt <= incoming.OccurredAt);
                var alreadyStored = await db.SimulationEvents.AsNoTracking().AnyAsync(e =>
                    e.EventId == impressionId &&
                    e.EventType == "impression" &&
                    e.RunId == incoming.RunId &&
                    e.AgentId == incoming.AgentId &&
                    e.CandidateId == incoming.CandidateId &&
                    e.OccurredAt <= incoming.OccurredAt,
                    cancellationToken);
                if (!earlierInBatch && !alreadyStored)
                    return BadRequest(new { error = $"impression_event_id {impressionId} is missing or unrelated" });
            }
            if (incoming.CausationEventId is Guid causationId)
            {
                var sourceIndex = request.Events.FindIndex(e => e.EventId == causationId);
                var sourceInBatch = sourceIndex >= 0 ? request.Events[sourceIndex] : null;
                var sourceType = incoming.EventType switch
                {
                    "match" => "like",
                    "message_observed" => "message_sent",
                    "message_sent" => "message_observed",
                    _ => null
                };
                var sourceStored = sourceInBatch is null
                    ? await db.SimulationEvents.AsNoTracking()
                        .SingleOrDefaultAsync(e => e.EventId == causationId, cancellationToken)
                    : null;
                var sourceEventType = sourceInBatch?.EventType ?? sourceStored?.EventType;
                var sourceTypeMatches = sourceEventType == sourceType ||
                    incoming.EventType == "message_sent" &&
                    sourceEventType is "match" or "conversation_decision";
                var sourceMatches = sourceInBatch is not null
                    ? sourceIndex < Array.IndexOf(eventIds, incoming.EventId) &&
                      sourceTypeMatches &&
                      sourceInBatch.OccurredAt <= incoming.OccurredAt &&
                      (incoming.EventType == "match" || sourceInBatch.ConversationId == incoming.ConversationId)
                    : sourceStored is not null &&
                      sourceTypeMatches &&
                      sourceStored.OccurredAt <= incoming.OccurredAt &&
                      (incoming.EventType == "match" || sourceStored.ConversationId == incoming.ConversationId);
                if (!sourceMatches)
                    return BadRequest(new { error = $"causation_event_id {causationId} is missing or unrelated" });

                if (incoming.EventType == "message_observed" &&
                    (sourceInBatch?.MessageId ?? sourceStored?.MessageId) != incoming.MessageId)
                    return BadRequest(new { error = "observed message does not match its sent event" });

                if (incoming.EventType == "match" &&
                    ((sourceInBatch?.IsMutual ?? sourceStored?.IsMutual) != true ||
                     (sourceInBatch?.RunId ?? sourceStored?.RunId) != incoming.RunId ||
                     (sourceInBatch?.AgentId ?? sourceStored?.AgentId) != incoming.AgentId ||
                     (sourceInBatch?.CandidateId ?? sourceStored?.CandidateId) != incoming.CandidateId))
                    return BadRequest(new { error = "match causation must reference this agent's like for the candidate" });
                if (incoming.EventType == "message_sent" && sourceEventType == "match" &&
                    (sourceInBatch?.CandidateId ?? sourceStored?.CandidateId) != incoming.CandidateId)
                    return BadRequest(new { error = "initiating message must target the matched candidate" });
                if (incoming.EventType == "message_sent" && sourceEventType == "conversation_decision" &&
                    ((sourceInBatch?.CandidateId ?? sourceStored?.CandidateId) != incoming.CandidateId ||
                     (sourceInBatch?.ConversationId ?? sourceStored?.ConversationId) != incoming.ConversationId))
                    return BadRequest(new { error = "message must target the conversation decision's candidate and conversation" });
            }

            db.SimulationEvents.Add(incoming);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
                created++;
            }
            catch (DbUpdateException)
            {
                await transaction.RollbackAsync(cancellationToken);
                return Conflict(new { error = "event insert conflict; no batch rows were committed" });
            }
        }

        if (conflictIds.Count > 0)
        {
            await transaction.RollbackAsync(cancellationToken);
            return Conflict(new { error = "event_id already exists with different content", eventIds = conflictIds });
        }

        await transaction.CommitAsync(cancellationToken);
        return Ok(new { created, duplicates });
    }

    private static string? Validate(IReadOnlyCollection<SimulationEventInput> events)
    {
        foreach (var e in events)
        {
            if (e.EventId == Guid.Empty || e.RunId == Guid.Empty)
                return "event_id and run_id must be non-empty UUIDs";
            if (e.SchemaVersion is not (1 or 2) || !e.Synthetic)
                return "only synthetic schema_version 1 or 2 events are accepted";
            if (string.IsNullOrWhiteSpace(e.AgentId) || e.AgentId.Length > 128 ||
                string.IsNullOrWhiteSpace(e.PolicyVersion) || e.PolicyVersion.Length > 64)
                return "agent_id or policy_version is invalid";
            if (!EventTypes.Contains(e.EventType))
                return $"unsupported event_type: {e.EventType}";
            if (e.OccurredAt.Offset != TimeSpan.Zero)
                return "occurred_at must use UTC";
            if (e.CandidateId?.Length > 450 || e.Source?.Length > 64 ||
                e.CandidateSetId?.Length > 128 || e.MatchSessionId?.Length > 128 ||
                e.DecisionReason?.Length > 128 || e.Operation?.Length > 128 ||
                e.ErrorCode?.Length > 128 || e.AgentSnapshotId?.Length > 128 ||
                e.CandidateSnapshotId?.Length > 128 || e.ModelId?.Length > 128 ||
                e.PromptVersion?.Length > 64)
                return "candidate or session field exceeds its maximum length";
            if (e.Rank is < 1 || e.Score is double score && (!double.IsFinite(score) || score is < 0 or > 100))
                return "rank or score is outside its allowed range";
            if (e.ApiStatus is < 100 or > 599 || e.HttpStatus is < 100 or > 599)
                return "HTTP status must be between 100 and 599";

            var needsCandidate = e.EventType is "impression" or "profile_view" or "like" or "dislike" or "no_action";
            if (needsCandidate && string.IsNullOrWhiteSpace(e.CandidateId))
                return $"{e.EventType} requires candidate_id";
            if (e.EventType == "impression" &&
                (string.IsNullOrWhiteSpace(e.CandidateSetId) || e.Rank is null || e.Score is null))
                return "impression requires candidate_set_id, rank and score";
            if (e.EventType is "profile_view" or "like" or "dislike" or "no_action")
            {
                if (e.ImpressionEventId is null)
                    return $"{e.EventType} requires impression_event_id";
            }
            if ((e.EventType is "profile_view" or "like" or "dislike") &&
                e.ApiStatus is not >= 200 and <= 299)
                return $"{e.EventType} requires a successful api_status";
            if (e.EventType == "like" && e.IsMutual is null)
                return "like requires is_mutual";
            if (e.EventType == "dislike" && e.Disliked is null)
                return "dislike requires disliked";
            if (e.EventType == "impression" &&
                (string.IsNullOrWhiteSpace(e.Source) || string.IsNullOrWhiteSpace(e.CandidateSetId)))
                return "impression requires source and candidate_set_id";
            if (e.EventType == "no_action" && string.IsNullOrWhiteSpace(e.DecisionReason))
                return "no_action requires decision_reason";
            if (e.EventType == "error" &&
                (string.IsNullOrWhiteSpace(e.Operation) || string.IsNullOrWhiteSpace(e.ErrorCode)))
                return "error requires operation and error_code";
            if (e.EventType is "run_started" or "run_completed" && e.SchemaVersion < 2)
                return $"{e.EventType} requires schema_version 2";
            if (e.EventType == "match" &&
                (e.SchemaVersion < 2 || e.ConversationId is null || e.CausationEventId is null ||
                 string.IsNullOrWhiteSpace(e.CandidateId)))
                return "match requires schema_version 2, candidate_id, conversation_id and causation_event_id";
            if (e.EventType is "message_sent" or "message_observed" &&
                (e.SchemaVersion < 2 || e.ConversationId is null || e.MessageId is null ||
                 e.CausationEventId is null || string.IsNullOrWhiteSpace(e.CandidateId)))
                return $"{e.EventType} requires schema_version 2, candidate, conversation, message and causation IDs";
            if (e.EventType == "conversation_decision" &&
                (e.SchemaVersion < 2 || e.ConversationId is null ||
                 string.IsNullOrWhiteSpace(e.CandidateId) ||
                 e.Operation is not ("send" or "defer" or "ignore" or "end") ||
                 string.IsNullOrWhiteSpace(e.DecisionReason)))
                return "conversation_decision requires schema_version 2, candidate, conversation, operation and decision_reason";
            if (e.EventType is "match" or "message_sent" or "message_observed" &&
                (e.CandidateId?.Length > 450))
                return "candidate_id exceeds its maximum length";
            if (e.ClusterRank is JsonElement clusterRank &&
                clusterRank.ValueKind != JsonValueKind.Object)
                return "cluster_rank must be a JSON object";
        }

        // Validate action references from events in the same request before opening a transaction.
        for (var actionIndex = 0; actionIndex < events.Count; actionIndex++)
        {
            var action = events.ElementAt(actionIndex);
            if (action.ImpressionEventId is not Guid impressionId)
                continue;
            var impressionIndex = events.ToList().FindIndex(e => e.EventId == impressionId);
            if (impressionIndex >= 0)
            {
                var impression = events.ElementAt(impressionIndex);
                if (impressionIndex >= actionIndex ||
                    impression.EventType != "impression" || impression.RunId != action.RunId ||
                    impression.AgentId != action.AgentId || impression.CandidateId != action.CandidateId ||
                    impression.OccurredAt > action.OccurredAt)
                    return $"impression_event_id {action.ImpressionEventId} does not match action";
            }
            else if (action.EventType is "profile_view" or "like" or "dislike" or "no_action")
            {
                // The database lookup in the transaction confirms pre-existing impressions.
                continue;
            }
        }
        return null;
    }

    private static bool FixedTimeEquals(string expected, string provided)
    {
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var providedBytes = Encoding.UTF8.GetBytes(provided);
        return expectedBytes.Length == providedBytes.Length &&
               CryptographicOperations.FixedTimeEquals(expectedBytes, providedBytes);
    }

    private static bool Equivalent(SimulationEvent left, SimulationEvent right) =>
        left.RunId == right.RunId &&
        left.SchemaVersion == right.SchemaVersion &&
        left.AgentId == right.AgentId &&
        left.EventType == right.EventType &&
        left.OccurredAt == right.OccurredAt &&
        left.PolicyVersion == right.PolicyVersion &&
        left.Synthetic == right.Synthetic &&
        left.CandidateId == right.CandidateId &&
        left.ImpressionEventId == right.ImpressionEventId &&
        left.CausationEventId == right.CausationEventId &&
        left.ConversationId == right.ConversationId &&
        left.MessageId == right.MessageId &&
        left.AgentSnapshotId == right.AgentSnapshotId &&
        left.CandidateSnapshotId == right.CandidateSnapshotId &&
        left.ModelId == right.ModelId &&
        left.PromptVersion == right.PromptVersion &&
        left.UsedFallback == right.UsedFallback &&
        left.Source == right.Source &&
        left.CandidateSetId == right.CandidateSetId &&
        left.Rank == right.Rank &&
        left.Score == right.Score &&
        left.ClusterRankJson == right.ClusterRankJson &&
        left.MatchSessionId == right.MatchSessionId &&
        left.ApiStatus == right.ApiStatus &&
        left.IsMutual == right.IsMutual &&
        left.Disliked == right.Disliked &&
        left.DecisionReason == right.DecisionReason &&
        left.Operation == right.Operation &&
        left.HttpStatus == right.HttpStatus &&
        left.ErrorCode == right.ErrorCode &&
        left.Retryable == right.Retryable;
}

public sealed class SimulationEventBatchRequest
{
    [JsonPropertyName("events")]
    public List<SimulationEventInput> Events { get; set; } = [];
}

public sealed class SimulationEventInput
{
    [JsonPropertyName("event_id")] public Guid EventId { get; set; }
    [JsonPropertyName("run_id")] public Guid RunId { get; set; }
    [JsonPropertyName("schema_version")] public int SchemaVersion { get; set; } = 1;
    [JsonPropertyName("agent_id")] public string AgentId { get; set; } = "";
    [JsonPropertyName("event_type")] public string EventType { get; set; } = "";
    [JsonPropertyName("occurred_at")] public DateTimeOffset OccurredAt { get; set; }
    [JsonPropertyName("policy_version")] public string PolicyVersion { get; set; } = "";
    [JsonPropertyName("synthetic")] public bool Synthetic { get; set; } = true;
    [JsonPropertyName("candidate_id")] public string? CandidateId { get; set; }
    [JsonPropertyName("impression_event_id")] public Guid? ImpressionEventId { get; set; }
    [JsonPropertyName("causation_event_id")] public Guid? CausationEventId { get; set; }
    [JsonPropertyName("conversation_id")] public Guid? ConversationId { get; set; }
    [JsonPropertyName("message_id")] public Guid? MessageId { get; set; }
    [JsonPropertyName("agent_snapshot_id")] public string? AgentSnapshotId { get; set; }
    [JsonPropertyName("candidate_snapshot_id")] public string? CandidateSnapshotId { get; set; }
    [JsonPropertyName("model_id")] public string? ModelId { get; set; }
    [JsonPropertyName("prompt_version")] public string? PromptVersion { get; set; }
    [JsonPropertyName("used_fallback")] public bool? UsedFallback { get; set; }
    [JsonPropertyName("source")] public string? Source { get; set; }
    [JsonPropertyName("candidate_set_id")] public string? CandidateSetId { get; set; }
    [JsonPropertyName("rank")] public int? Rank { get; set; }
    [JsonPropertyName("score")] public double? Score { get; set; }
    [JsonPropertyName("cluster_rank")] public JsonElement? ClusterRank { get; set; }
    [JsonPropertyName("match_session_id")] public string? MatchSessionId { get; set; }
    [JsonPropertyName("api_status")] public int? ApiStatus { get; set; }
    [JsonPropertyName("is_mutual")] public bool? IsMutual { get; set; }
    [JsonPropertyName("disliked")] public bool? Disliked { get; set; }
    [JsonPropertyName("decision_reason")] public string? DecisionReason { get; set; }
    [JsonPropertyName("operation")] public string? Operation { get; set; }
    [JsonPropertyName("http_status")] public int? HttpStatus { get; set; }
    [JsonPropertyName("error_code")] public string? ErrorCode { get; set; }
    [JsonPropertyName("retryable")] public bool? Retryable { get; set; }

    public SimulationEvent ToEntity() => new()
    {
        EventId = EventId,
        RunId = RunId,
        SchemaVersion = SchemaVersion,
        AgentId = AgentId,
        EventType = EventType,
        OccurredAt = DateTime.SpecifyKind(
            new DateTime(OccurredAt.UtcDateTime.Ticks - OccurredAt.UtcDateTime.Ticks % 10, DateTimeKind.Utc),
            DateTimeKind.Utc),
        PolicyVersion = PolicyVersion,
        Synthetic = Synthetic,
        CandidateId = CandidateId,
        ImpressionEventId = ImpressionEventId,
        CausationEventId = CausationEventId,
        ConversationId = ConversationId,
        MessageId = MessageId,
        AgentSnapshotId = AgentSnapshotId,
        CandidateSnapshotId = CandidateSnapshotId,
        ModelId = ModelId,
        PromptVersion = PromptVersion,
        UsedFallback = UsedFallback,
        Source = Source,
        CandidateSetId = CandidateSetId,
        Rank = Rank,
        Score = Score,
        ClusterRankJson = ClusterRank?.GetRawText(),
        MatchSessionId = MatchSessionId,
        ApiStatus = ApiStatus,
        IsMutual = IsMutual,
        Disliked = Disliked,
        DecisionReason = DecisionReason,
        Operation = Operation,
        HttpStatus = HttpStatus,
        ErrorCode = ErrorCode,
        Retryable = Retryable
    };
}
