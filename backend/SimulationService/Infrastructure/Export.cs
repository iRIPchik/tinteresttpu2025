using System.Data;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;

namespace SimulationService.Infrastructure;

public static class Export
{
    public static async Task Write(Store store, Guid id, string directory)
    {
        await using var db = store.Open();
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var run = await db.Runs.AsNoTracking().SingleAsync(r => r.RunId == id);
        Directory.CreateDirectory(directory);
        async Task Dump<T>(string name, IQueryable<T> rows)
        {
            await using var file = new StreamWriter(Path.Combine(directory, name + ".jsonl"));
            await foreach (var row in rows.AsAsyncEnumerable())
            {
                var node = Wire.Node(row!).AsObject();
                foreach (var (k, v) in node.ToArray())
                    if (k.EndsWith("_json") && v != null) node[k] = JsonNode.Parse(v.ToString());
                await file.WriteLineAsync(node.ToJsonString());
            }
        }
        var events = db.Events.AsNoTracking().Where(e => e.RunId == id);
        var sessions = db.DecisionSessions.AsNoTracking().Where(s => s.RunId == id);
        var agents = db.Agents.AsNoTracking().Where(a => a.RunId == id);
        await Dump("events", events.OrderBy(e => e.SequenceNo));
        await Dump("sessions", sessions.OrderBy(s => s.StartedAtVirtual));
        await Dump("rounds", db.DecisionRounds.AsNoTracking().Where(r => sessions.Any(s => s.SessionId == r.SessionId)));
        await Dump("calls", db.ModelCalls.AsNoTracking().Where(c => sessions.Any(s => s.SessionId == c.SessionId)));
        await Dump("api", db.ApiCallLogs.AsNoTracking().Where(a => events.Any(e => e.EventId == a.EventId)));
        await Dump("agents", agents.Select(a => new { a.AgentId, a.SiteUserId, a.PersonaJson, a.CurrentGoal, a.LifecycleStatus }));
        await Dump("states", db.AgentStates.AsNoTracking().Where(x => agents.Any(a => a.AgentId == x.AgentId)));
        await Dump("memories", db.AgentMemories.AsNoTracking().Where(x => agents.Any(a => a.AgentId == x.AgentId)));
        await Dump("contacts", db.ContactMemories.AsNoTracking().Where(x => agents.Any(a => a.AgentId == x.AgentId)));
        await Dump("tasks", db.QueueEvents.AsNoTracking().Where(x => agents.Any(a => a.AgentId == x.AgentId)));
        var counts = await events.GroupBy(e => e.EventType).Select(g => new { type = g.Key, count = g.Count() }).ToListAsync();
        var decisions = sessions.Where(s => s.Scope == "agent_step" && s.CompletedAtVirtual != null);
        var metrics = new Dictionary<string, long>
        {
            ["agents"] = await agents.CountAsync(),
            ["decisions"] = await decisions.CountAsync(),
            ["debates"] = await decisions.CountAsync(s => s.DebateRequired == true),
            ["stale"] = await decisions.CountAsync(s => s.Status == "stale"),
            ["failed"] = await decisions.CountAsync(s => s.Status == "failed"),
            ["tokens_used"] = run.TokensUsed,
            ["model_attempts"] = await db.ModelCalls.CountAsync(c => sessions.Any(s => s.SessionId == c.SessionId)),
            ["api_attempts"] = await db.ApiCallLogs.CountAsync(c => events.Any(e => e.EventId == c.EventId))
        };
        foreach (var item in counts) metrics["events." + item.type] = item.count;
        await File.WriteAllLinesAsync(Path.Combine(directory, "metrics.csv"),
            metrics.OrderBy(x => x.Key).Select(x => $"{x.Key},{x.Value}").Prepend("metric,value"));
        await using (var csv = new StreamWriter(Path.Combine(directory, "events.csv")))
        {
            await csv.WriteLineAsync("sequence_no,event_id,agent_id,session_id,causation_event_id,event_type,occurred_at_virtual,occurred_at_wall");
            await foreach (var e in events.OrderBy(e => e.SequenceNo).AsAsyncEnumerable())
                await csv.WriteLineAsync($"{e.SequenceNo},{e.EventId},{e.AgentId},{e.SessionId},{e.CausationEventId},{e.EventType},{e.OccurredAtVirtual:O},{e.OccurredAtWall:O}");
        }
        var manifest = JsonNode.Parse(run.ManifestJson)!;
        foreach (var persona in manifest["config"]!["agents"]!.AsArray()) persona!.AsObject().Remove("secret_ref");
        manifest["config"]!["settings"]!.AsObject().Remove("key_ref");
        await File.WriteAllTextAsync(Path.Combine(directory, "run.json"), Wire.Json(new { id, manifest, status = run.Status.ToString(),
            run.LastSequence, run.TokenBudget, run.TokensUsed, run.TokensReserved, run.VirtualNow, checkpoint = JsonNode.Parse(run.CheckpointJson!),
            counts }));
        await transaction.CommitAsync();
    }
}
