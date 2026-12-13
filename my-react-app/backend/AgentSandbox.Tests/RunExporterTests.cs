using System.Text.Json;
using AgentSandbox.Export;
using Xunit;

namespace AgentSandbox.Tests;

public sealed class RunExporterTests
{
    [Fact]
    public async Task ExportAsync_ReportsMalformedAndDuplicateRowsAndWritesCleanJsonlAndCsv()
    {
        var root = Path.Combine(Path.GetTempPath(), "agent-export-" + Guid.NewGuid().ToString("N"));
        var source = Path.Combine(root, "source");
        var output = Path.Combine(root, "export");
        Directory.CreateDirectory(source);
        var runId = Guid.NewGuid();
        var impressionId = Guid.NewGuid();
        var impression = new SandboxEvent
        {
            EventId = impressionId,
            RunId = runId,
            AgentId = "agent-a",
            EventType = "impression",
            OccurredAt = DateTimeOffset.UtcNow,
            PolicyVersion = "rule-v1",
            CandidateId = "candidate-a",
            CandidateSetId = "set-a",
            Source = "matching_batch",
            Rank = 1,
            Score = 80,
            AgentSnapshotId = "agent-snapshot-hash",
            CandidateSnapshotId = "candidate-snapshot-hash",
            ModelId = "model-a",
            PromptVersion = "prompt-v2",
            UsedFallback = false
        };
        var decision = new SandboxEvent
        {
            EventId = Guid.NewGuid(),
            RunId = runId,
            AgentId = "agent-a",
            EventType = "no_action",
            OccurredAt = DateTimeOffset.UtcNow.AddSeconds(1),
            PolicyVersion = "rule-v1",
            CandidateId = "candidate-a",
            ImpressionEventId = impressionId,
            DecisionReason = "threshold"
        };
        var serializedImpression = JsonSerializer.Serialize(impression);
        var distinctImpression = impression with
        {
            EventId = Guid.NewGuid(),
            CandidateId = "candidate-b",
            CandidateSetId = "set-b",
            AgentSnapshotId = "agent-snapshot-hash",
            CandidateSnapshotId = "candidate-snapshot-hash",
            ModelId = "model-a",
            PromptVersion = "prompt-v2",
            UsedFallback = false
        };
        await File.WriteAllLinesAsync(Path.Combine(source, "events.jsonl"),
        [
            serializedImpression,
            JsonSerializer.Serialize(decision),
            serializedImpression,
            JsonSerializer.Serialize(distinctImpression),
            "{not-json"
        ]);

        try
        {
            var report = await RunExporter.ExportAsync(runId, source, output);

            Assert.Equal(5, report.TotalRows);
            Assert.Equal(2, report.ValidRows);
            Assert.Equal(3, report.InvalidRows);
            Assert.Equal(1, report.DuplicateEventIds);
            Assert.Contains(report.InvalidEvents, row => row.Reason == "invalid_json");
            Assert.Contains(report.InvalidEvents, row => row.Reason == "duplicate_event_id");
            Assert.Equal(2, (await File.ReadAllLinesAsync(Path.Combine(output, "events.jsonl"))).Length);
            var csv = await File.ReadAllTextAsync(Path.Combine(output, "events.csv"));
            Assert.Contains("event_type", csv);
            Assert.Contains("agent_snapshot_id", csv);
            Assert.Contains("candidate_snapshot_id", csv);
            Assert.Contains("model_id", csv);
            Assert.Contains("used_fallback", csv);
            var dataRow = Assert.Single(
                csv.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries),
                line => line.Contains("agent-snapshot-hash", StringComparison.Ordinal));
            Assert.Equal(26, dataRow.Split(',').Length);
            using var quality = JsonDocument.Parse(await File.ReadAllTextAsync(
                Path.Combine(output, "quality-report.json")));
            Assert.Equal(3, quality.RootElement.GetProperty("invalidRows").GetInt32());
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
