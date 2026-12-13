using System.Globalization;
using System.Text;
using System.Text.Json;

namespace AgentSandbox.Export;

public sealed record InvalidExportRow(string SourceFile, int Line, Guid? EventId, string Reason);
public sealed record ExportQualityReport(
    Guid RunId,
    int TotalRows,
    int ValidRows,
    int InvalidRows,
    int DuplicateEventIds,
    Dictionary<string, int> EventCounts,
    List<InvalidExportRow> InvalidEvents);

public static class RunExporter
{
    private static readonly HashSet<string> KnownTypes =
    [
        "impression", "profile_view", "like", "dislike", "no_action", "error",
        "run_started", "run_completed", "match", "message_sent", "message_observed"
    ];

    public static async Task<ExportQualityReport> ExportAsync(
        Guid runId,
        string sourceDirectory,
        string outputDirectory,
        CancellationToken cancellationToken = default)
    {
        if (runId == Guid.Empty || !Directory.Exists(sourceDirectory))
            throw new ArgumentException("A non-empty run ID and existing artifact directory are required.");

        Directory.CreateDirectory(outputDirectory);
        var rows = new List<(string File, int Line, string Raw, SandboxEvent? Event)>();
        var files = new List<string>();
        var singleAgentLog = Path.Combine(sourceDirectory, "events.jsonl");
        if (File.Exists(singleAgentLog))
            files.Add(singleAgentLog);
        var agentsDirectory = Path.Combine(sourceDirectory, "agents");
        if (Directory.Exists(agentsDirectory))
            files.AddRange(Directory.EnumerateDirectories(agentsDirectory)
                .Select(path => Path.Combine(path, "events.jsonl")).Where(File.Exists));
        if (files.Count == 0)
            throw new InvalidDataException("No event logs were found in the run artifact directory.");
        if (files.Any(path => Path.GetFullPath(path).Equals(
                Path.GetFullPath(Path.Combine(outputDirectory, "events.jsonl")), StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("The export directory must not overwrite the source event log.");
        foreach (var file in files.Order(StringComparer.Ordinal))
        {
            var lines = await File.ReadAllLinesAsync(file, cancellationToken);
            for (var index = 0; index < lines.Length; index++)
            {
                if (string.IsNullOrWhiteSpace(lines[index]))
                    continue;
                SandboxEvent? item = null;
                try
                {
                    item = JsonSerializer.Deserialize<SandboxEvent>(lines[index]);
                }
                catch (JsonException)
                {
                    // The raw row is preserved and reported below.
                }
                rows.Add((file, index + 1, lines[index], item));
            }
        }

        var matchingRows = rows.Where(row => row.Event is null || row.Event.RunId == runId).ToList();
        var allIds = matchingRows
            .Where(row => row.Event is not null)
            .GroupBy(row => row.Event!.EventId)
            .ToDictionary(group => group.Key, group => group.Count());
        var duplicateIds = allIds.Where(pair => pair.Value > 1).Select(pair => pair.Key).ToHashSet();
        var events = matchingRows.Where(row => row.Event is not null)
            .Select(row => row.Event!)
            .ToArray();
        var invalidRows = new List<InvalidExportRow>();

        foreach (var row in matchingRows)
        {
            var item = row.Event;
            string? reason = item is null ? "invalid_json" : ValidateShape(item);
            if (reason is null && duplicateIds.Contains(item!.EventId))
                reason = "duplicate_event_id";
            if (reason is null)
                reason = ValidateCausality(item!, events);
            if (reason is not null)
                invalidRows.Add(new(Path.GetRelativePath(sourceDirectory, row.File), row.Line, item?.EventId, reason));
        }

        var invalidKeySet = invalidRows
            .Where(row => row.EventId.HasValue)
            .Select(row => row.EventId!.Value)
            .ToHashSet();
        var validEvents = events
            .Where(item => !invalidKeySet.Contains(item.EventId) && !duplicateIds.Contains(item.EventId))
            .OrderBy(item => item.OccurredAt)
            .ThenBy(item => item.EventId)
            .ToArray();

        await WriteJsonLinesAsync(Path.Combine(outputDirectory, "events.jsonl"), validEvents, cancellationToken);
        await WriteJsonLinesAsync(Path.Combine(outputDirectory, "invalid-events.jsonl"),
            matchingRows.Where(row => row.Event is null || invalidKeySet.Contains(row.Event.EventId))
                .Select(row => row.Raw), cancellationToken);
        await WriteCsvAsync(Path.Combine(outputDirectory, "events.csv"), validEvents, cancellationToken);
        var counts = events.GroupBy(item => item.EventType, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.Ordinal);
        var report = new ExportQualityReport(
            runId,
            matchingRows.Count,
            validEvents.Length,
            invalidRows.Count,
            duplicateIds.Count,
            counts,
            invalidRows);
        await File.WriteAllTextAsync(
            Path.Combine(outputDirectory, "quality-report.json"),
            JsonSerializer.Serialize(report, new JsonSerializerOptions(JsonSerializerDefaults.Web) { WriteIndented = true }),
            cancellationToken);
        return report;
    }

    private static string? ValidateShape(SandboxEvent item)
    {
        if (item.EventId == Guid.Empty || item.RunId == Guid.Empty)
            return "missing_event_or_run_id";
        if (item.SchemaVersion is not (1 or 2) || !item.Synthetic)
            return "unsupported_schema_or_non_synthetic_event";
        if (!KnownTypes.Contains(item.EventType))
            return "unknown_event_type";
        if (item.OccurredAt.Offset != TimeSpan.Zero)
            return "occurred_at_not_utc";
        if (string.IsNullOrWhiteSpace(item.AgentId) || string.IsNullOrWhiteSpace(item.PolicyVersion))
            return "missing_agent_or_policy_version";
        if (item.EventType == "impression" &&
            (string.IsNullOrWhiteSpace(item.CandidateId) || string.IsNullOrWhiteSpace(item.CandidateSetId) ||
             item.Rank is null or < 1 || item.Score is null or < 0 or > 100))
            return "invalid_impression_fields";
        if (item.EventType is "profile_view" or "like" or "dislike" or "no_action")
        {
            if (item.ImpressionEventId is null || string.IsNullOrWhiteSpace(item.CandidateId))
                return "missing_impression_causation";
        }
        if (item.EventType == "profile_view" && item.ApiStatus is not >= 200 and <= 299)
            return "profile_view_not_confirmed";
        if (item.EventType == "like" && (item.ApiStatus is not >= 200 and <= 299 || item.IsMutual is null))
            return "like_not_confirmed";
        if (item.EventType == "dislike" && (item.ApiStatus is not >= 200 and <= 299 || item.Disliked != true))
            return "dislike_not_confirmed";
        if (item.EventType == "error" &&
            (string.IsNullOrWhiteSpace(item.Operation) || string.IsNullOrWhiteSpace(item.ErrorCode)))
            return "error_missing_operation_or_code";
        if (item.EventType == "match" &&
            (item.SchemaVersion < 2 || item.ConversationId is null || item.CausationEventId is null))
            return "match_missing_v2_links";
        if (item.EventType is "message_sent" or "message_observed" &&
            (item.SchemaVersion < 2 || item.ConversationId is null || item.MessageId is null ||
             item.CausationEventId is null || string.IsNullOrWhiteSpace(item.CandidateId)))
            return "message_event_missing_v2_links";
        return null;
    }

    private static string? ValidateCausality(SandboxEvent item, IReadOnlyCollection<SandboxEvent> events)
    {
        if (item.ImpressionEventId is Guid impressionId)
        {
            var impression = events.FirstOrDefault(row => row.EventId == impressionId);
            if (impression is null || impression.EventType != "impression" ||
                impression.RunId != item.RunId || impression.AgentId != item.AgentId ||
                impression.CandidateId != item.CandidateId || impression.OccurredAt > item.OccurredAt)
                return "impression_link_missing_or_unrelated";
        }
        if (item.CausationEventId is Guid causationId)
        {
            var causation = events.FirstOrDefault(row => row.EventId == causationId);
            if (causation is null || item.EventType != "match" && causation.ConversationId != item.ConversationId ||
                causation.OccurredAt > item.OccurredAt)
                return "causation_link_missing_or_unrelated";
            var validType = item.EventType switch
            {
                "match" => causation.EventType == "like" && causation.CandidateId == item.CandidateId &&
                           causation.IsMutual == true && causation.AgentId == item.AgentId,
                "message_observed" => causation.EventType == "message_sent" && causation.MessageId == item.MessageId,
                "message_sent" => causation.EventType is "match" or "message_observed",
                _ => true
            };
            if (!validType)
                return "causation_event_type_mismatch";
        }
        return null;
    }

    private static async Task WriteJsonLinesAsync(
        string path,
        IEnumerable<SandboxEvent> events,
        CancellationToken cancellationToken) =>
        await WriteJsonLinesAsync(path, events.Select(item => JsonSerializer.Serialize(item)), cancellationToken);

    private static async Task WriteJsonLinesAsync(
        string path,
        IEnumerable<string> lines,
        CancellationToken cancellationToken) =>
        await File.WriteAllLinesAsync(path, lines, cancellationToken);

    private static async Task WriteCsvAsync(
        string path,
        IEnumerable<SandboxEvent> events,
        CancellationToken cancellationToken)
    {
        var builder = new StringBuilder();
        builder.AppendLine("schema_version,event_id,run_id,agent_id,event_type,occurred_at,policy_version,candidate_id,source,candidate_set_id,rank,score,match_session_id,impression_event_id,conversation_id,message_id,causation_event_id,agent_snapshot_id,candidate_snapshot_id,model_id,prompt_version,used_fallback,api_status,is_mutual,disliked,error_code");
        foreach (var item in events)
        {
            var values = new string?[]
            {
                item.SchemaVersion.ToString(CultureInfo.InvariantCulture),
                item.EventId.ToString(), item.RunId.ToString(), item.AgentId, item.EventType,
                item.OccurredAt.ToString("O", CultureInfo.InvariantCulture), item.PolicyVersion,
                item.CandidateId, item.Source, item.CandidateSetId, item.Rank?.ToString(CultureInfo.InvariantCulture),
                item.Score?.ToString(CultureInfo.InvariantCulture),
                item.MatchSessionId, item.ImpressionEventId?.ToString(), item.ConversationId?.ToString(),
                item.MessageId?.ToString(), item.CausationEventId?.ToString(), item.AgentSnapshotId,
                item.CandidateSnapshotId, item.ModelId, item.PromptVersion, item.UsedFallback?.ToString(),
                item.ApiStatus?.ToString(),
                item.IsMutual?.ToString(), item.Disliked?.ToString(), item.ErrorCode
            };
            builder.AppendLine(string.Join(',', values.Select(Csv)));
        }
        await File.WriteAllTextAsync(path, builder.ToString(), cancellationToken);
    }

    private static string Csv(string? value)
    {
        value ??= "";
        return "\"" + value.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    }
}
