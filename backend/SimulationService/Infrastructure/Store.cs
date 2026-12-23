using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace SimulationService.Infrastructure;

public sealed record Manifest(string Id, Experiment Config, Dictionary<string, string> Arguments,
    string ClockMode = "real_time", int RetryCount = 1_000_000, string SchemaVersion = "1");
public sealed class StopStepException : Exception;
public sealed record Lease(Guid RunId, Guid AgentId, Guid TaskId, string Owner);

// A fresh context per short transaction. No HTTP await inside a database transaction.
public sealed class Store(IDbContextFactory<SimulationDbContext> factory, TimeProvider clock)
{
    public SimulationDbContext Open() => factory.CreateDbContext();
    public DateTimeOffset Wall => clock.GetUtcNow();
    public DateTimeOffset Now(SimulationRun run) => run.Status == RunStatus.Running && Wall > run.UpdatedAtWall
        ? run.VirtualNow + (Wall - run.UpdatedAtWall) : run.VirtualNow;

    public async Task<Guid> Create(Experiment experiment, CancellationToken ct = default)
    {
        experiment.Validate();
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Wire.Json(new { experiment, Catalog.Fields }))));
        await using var db = Open();
        var now = Wall;
        var run = new SimulationRun { RunId = Guid.NewGuid(), VirtualNow = now, StartedAtWall = now, UpdatedAtWall = now,
            Status = RunStatus.Running, ModelId = experiment.Roles["decision"].Model, ModelProvider = experiment.Settings.Provider,
            TokenBudget = experiment.Settings.TokenBudget, ManifestJson = Wire.Json(new Manifest(hash, experiment, Catalog.Fields)) };
        db.Runs.Add(run);
        var tx = new Journal(db, run, now, now);
        var start = tx.Add("run_started", new { manifest = hash, experiment.Settings.EventSchema });
        foreach (var p in experiment.Agents)
        {
            var id = Guid.NewGuid();
            var weights = experiment.Memory.Parameters.ToDictionary(x => x.Key,
                x => x.Value with { Value = p.Initial.GetValueOrDefault(x.Key, x.Value.Value) });
            foreach (var (key, value) in experiment.Memory.Importance)
                weights["event." + key] = new Weight(p.Initial.GetValueOrDefault("event." + key, value), 0, 1);
            var state = new AgentState { AgentId = id, BehaviorState = p.Behavior, UpdatedAtVirtual = now,
                StateJson = Wire.Json(new { goal = p.Goal }), CoefficientsJson = Wire.Json(weights) };
            db.Agents.Add(new SimulationAgent { AgentId = id, RunId = run.RunId, SiteUserId = p.SiteUserId,
                PersonaJson = Wire.Json(p.Biography), CurrentGoal = p.Goal, CreatedAt = now, State = state,
                Credential = new() { AgentId = id, SecretRef = p.SecretRef, UpdatedAt = now } });
            SeedPersonaMemories(db, id, p, now);
            var initial = tx.Add("state_update", new { version = 1, p.Behavior, p.Goal, weights }, id, cause: start);
            if (p.Behavior is "left" or "deleted") continue;
            tx.Schedule(id, "agent_wake", initial, now.AddSeconds(p.StartAfterSeconds), "start");
            tx.Schedule(id, "poll", initial, now.AddSeconds(experiment.Settings.PollSeconds), "poll");
        }
        await db.SaveChangesAsync(ct);
        return run.RunId;
    }

    private static void SeedPersonaMemories(SimulationDbContext db, Guid agentId, Persona persona, DateTimeOffset now)
    {
        string Field(string key, string fallback) =>
            persona.Biography[key]?.ToString() is { Length: > 0 } value ? value : fallback;

        string Interests()
        {
            if (persona.Biography["interests"] is not JsonArray interests) return "интересы пока не указаны";
            var values = interests.Select(x => x?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray();
            return values.Length == 0 ? "интересы пока не указаны" : string.Join(", ", values);
        }

        var name = Field("name", "агент");
        var city = Field("city", "город не указан");
        var job = Field("job_title", Field("jobTitle", "занятие не указано"));
        var boundaries = Field("boundaries", "границы не указаны");
        var avoidance = Field("avoidance", "избегание не указано");
        var routine = Field("routine", "режим не указан");
        var platform = Field("platform", "отношение к платформе не указано");
        var facts = new[]
        {
            ("identity", 0.72, $"Профиль: {name}, {Field("age", "возраст не указан")} лет, {city}. Род занятий: {job}.",
                $"{name}: {city}, {job}"),
            ("interests", 0.64, $"Устойчивые интересы: {Interests()}.",
                $"Интересы: {Interests()}"),
            ("boundaries", 0.70, $"Личные границы: {boundaries} Избегание: {avoidance}.",
                $"Границы: {boundaries}"),
            ("goal_routine", 0.68, $"Цель: {persona.Goal}. Режим: {routine}. Отношение к платформе: {platform}.",
                $"Цель и режим: {persona.Goal}")
        };

        foreach (var (topic, score, detail, summary) in facts)
        {
            db.AgentMemories.Add(new AgentMemory
            {
                MemoryId = Guid.NewGuid(),
                AgentId = agentId,
                MemoryType = "persona_seed",
                ImportanceScore = (decimal)score,
                CreatedAtVirtual = now,
                ContentJson = Wire.Json(new MemoryItem(detail, summary, topic, "neutral", name, Mine: true))
            });
        }
    }

    public async Task<T> Write<T>(Guid runId, Func<Journal, Task<T>> action, CancellationToken ct = default,
        Lease? lease = null, bool allowPaused = false)
    {
        await using var db = Open();
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var run = await db.Runs.FromSql($"SELECT * FROM simulation_runs WHERE run_id={runId} FOR UPDATE").SingleAsync(ct);
        if (lease != null && ((!allowPaused && run.Status != RunStatus.Running) ||
            !await db.QueueEvents.AnyAsync(q => q.QueueEventId == lease.TaskId && q.AgentId == lease.AgentId &&
                q.ClaimedBy == lease.Owner && q.Status == QueueEventStatus.Running && q.LeaseUntil > Wall, ct)))
            throw new StopStepException();
        var tx = new Journal(db, run, Now(run), Wall);
        var result = await action(tx);
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return result;
    }

    public Task Control(Guid runId, string command, long extra = 0) => Write(runId, async tx =>
    {
        var run = tx.Run;
        var active = tx.Db.QueueEvents.Where(q => q.Agent!.RunId == runId && q.Status == QueueEventStatus.Running);
        switch (command)
        {
            case "pause" when run.Status == RunStatus.Running:
                tx.Freeze(await active.AnyAsync() ? RunStatus.PauseRequested : RunStatus.Paused, "manual");
                break;
            case "resume" when run.Status is RunStatus.Paused or RunStatus.PausedProvider:
                Wire.Check(!await active.AnyAsync(), "workers_still_active");
                Wire.Check(extra >= 0, "invalid_budget");
                run.TokenBudget = checked(run.TokenBudget + extra);
                run.Status = RunStatus.Running;
                run.UpdatedAtWall = tx.Wall;
                tx.Add("run_resumed", new { extra });
                break;
            case "finish" when !await active.AnyAsync() && run.CompletedAtWall == null:
                run.Status = RunStatus.Completed;
                run.CompletedAtWall = tx.Wall;
                await tx.Db.QueueEvents.Where(q => q.Agent!.RunId == runId && q.Status != QueueEventStatus.Completed && q.Status != QueueEventStatus.Failed)
                    .ExecuteUpdateAsync(b => b.SetProperty(q => q.Status, QueueEventStatus.Cancelled));
                tx.Add("run_completed", new { });
                break;
            default: throw new InvalidOperationException("invalid_run_transition");
        }
        return true;
    });
}

public sealed class Journal(SimulationDbContext db, SimulationRun run, DateTimeOffset now, DateTimeOffset wall)
{
    public SimulationDbContext Db => db;
    public SimulationRun Run => run;
    public DateTimeOffset Now => now;
    public DateTimeOffset Wall => wall;
    public Guid Add(string kind, object payload, Guid? agent = null, Guid? session = null, Guid? cause = null)
    {
        var id = Guid.NewGuid();
        db.Events.Add(new SimulationEvent { EventId = id, RunId = run.RunId, AgentId = agent, SessionId = session,
            SequenceNo = ++run.LastSequence, EventType = kind, PayloadJson = Wire.Json(payload),
            CausationEventId = cause, OccurredAtVirtual = now, OccurredAtWall = wall });
        run.VirtualNow = now;
        run.UpdatedAtWall = wall;
        run.CheckpointJson = Wire.Json(new { event_id = id, run.LastSequence, now, wall, run.TokensUsed, run.TokensReserved });
        return id;
    }
    public void Freeze(RunStatus status, string reason)
    {
        run.Status = status;
        Add("run_paused", new { reason });
    }
    public QueueEvent Schedule(Guid agent, string type, Guid source, DateTimeOffset due, string key, object? payload = null)
    {
        var q = new QueueEvent { QueueEventId = Guid.NewGuid(), AgentId = agent, CausationEventId = source,
            EventType = type, IdempotencyKey = key, VirtualAt = due, ScheduledAt = due,
            CreatedAtWall = wall, UpdatedAtWall = wall, PayloadJson = Wire.Json(payload ?? new { }) };
        db.QueueEvents.Add(q);
        return q;
    }
    public async Task Release(Lease lease, QueueEventStatus status, string? error = null)
    {
        var q = await db.QueueEvents.SingleAsync(q => q.QueueEventId == lease.TaskId && q.ClaimedBy == lease.Owner);
        q.Status = status;
        q.ClaimedBy = null;
        q.LeaseUntil = null;
        q.UpdatedAtWall = wall;
        q.LastErrorJson = error == null ? null : Wire.Json(new { error });
        if (status == QueueEventStatus.RetryScheduled) q.ScheduledAt = now.AddSeconds(2);
    }
}
