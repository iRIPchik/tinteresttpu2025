using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure;
using SimulationService.Infrastructure.Bridge;

namespace SimulationService.Application;

public sealed class SimulationController(Store store, TokenCache tokens, HttpClient http)
{
    public async Task Handle(Lease lease, CancellationToken ct = default)
    {
        await using var db = store.Open();
        var agent = await db.Agents.AsNoTracking().Include(a => a.State).Include(a => a.Credential).Include(a => a.Run)
            .SingleAsync(a => a.AgentId == lease.AgentId && a.RunId == lease.RunId, ct);
        var task = await db.QueueEvents.AsNoTracking().SingleAsync(q => q.QueueEventId == lease.TaskId, ct);
        var manifest = Wire.Read<Manifest>(agent.Run!.ManifestJson);
        var existing = await db.DecisionSessions.AsNoTracking().SingleOrDefaultAsync(s => s.QueueEventId == lease.TaskId, ct);
        var poll = task.EventType == "poll";
        var session = existing ?? new DecisionSession { SessionId = Guid.NewGuid(), RunId = lease.RunId, AgentId = lease.AgentId,
            QueueEventId = task.QueueEventId, Scope = poll ? "notification_poll" : "agent_step", StartedAtVirtual = store.Now(agent.Run) };
        var step = new Step(store, lease, manifest, agent, session, ct);
        var state = agent.State!;
        if (state.BehaviorState is "left" or "deleted" || existing?.CompletedAtVirtual != null)
        {
            await step.Save(async tx => { await tx.Release(lease, QueueEventStatus.Cancelled); return true; });
            return;
        }
        if (existing == null)
        {
            var context = new { persona = JsonNode.Parse(agent.PersonaJson), goal = agent.CurrentGoal, behavior = state.BehaviorState,
                parameters = Memory.Values(state.CoefficientsJson)
                    .Where(k => k.Key.StartsWith("personal.") || k.Key.StartsWith("platform.") || k.Key.StartsWith("session."))
                    .ToDictionary(),
                adjustable = Memory.Values(state.CoefficientsJson).Keys.Order(), overdue_seconds = Math.Max(0, (step.Start - task.VirtualAt).TotalSeconds),
                memory = poll ? null : await Memory.Context(step), untrusted_content = JsonNode.Parse(task.PayloadJson),
                virtual_time = step.Start.ToOffset(TimeSpan.FromMinutes(step.Settings.UtcOffsetMinutes)),
                trigger = task.EventType, context_version = state.Version };
            session.ContextJson = Wire.Json(context);
            await step.Save(tx =>
            {
                session.TriggerEventId = tx.Add(poll ? "notification_poll" : "agent_wake", new { task.QueueEventId, task.EventType, task.VirtualAt },
                    lease.AgentId, cause: task.CausationEventId);
                session.Status = "collecting";
                tx.Db.DecisionSessions.Add(session);
                return Task.FromResult(true);
            });
        }
        else await step.Restore();
        var site = new SiteClient(step, http, tokens);
        try { await site.Authenticate(); }
        catch (SiteFailure ex) when (ex.Message is "missing_account_secret" or "account_unavailable")
        {
            await step.Save(async tx =>
            {
                var current = await tx.Db.Agents.SingleAsync(a => a.AgentId == lease.AgentId);
                current.LifecycleStatus = "disabled";
                var failed = await tx.Db.DecisionSessions.SingleAsync(s => s.SessionId == step.Id);
                failed.Status = "failed";
                failed.CompletedAtVirtual = tx.Now;
                tx.Add("agent_stopped", new { reason = ex.Message }, current.AgentId, step.Id, step.Trigger);
                await tx.Db.QueueEvents.Where(q => q.AgentId == current.AgentId &&
                    (q.Status == QueueEventStatus.Pending || q.Status == QueueEventStatus.RetryScheduled))
                    .ExecuteUpdateAsync(b => b.SetProperty(q => q.Status, QueueEventStatus.Cancelled));
                await tx.Release(lease, QueueEventStatus.Failed, ex.Message);
                return true;
            });
            return;
        }
        var bridge = new TInterestBridge(step, site);
        if (poll) { await Poll(step, bridge); return; }
        var cycle = new Deliberation(step, bridge, new ModelAdapter(step, http));
        var (decision, result) = await cycle.Run();
        await Commit(step, cycle, decision, result, bridge);
    }

    static Task Commit(Step step, Deliberation cycle, Choice choice, ToolResult? result, TInterestBridge bridge) => step.Save(async tx =>
    {
        var lease = step.Lease;
        var id = lease.AgentId;
        var db = tx.Db;
        var state = await db.AgentStates.SingleAsync(s => s.AgentId == id);
        var agent = await db.Agents.SingleAsync(a => a.AgentId == id);
        var session = await db.DecisionSessions.SingleAsync(s => s.SessionId == step.Id);
        Wire.Check(state.Version == step.Version && session.CompletedAtVirtual == null, "version_changed");
        var before = new { state.Version, state.BehaviorState, agent.CurrentGoal };
        var applied = result == null || result.Status == "succeeded";
        var reviewedUpdates = (choice.ParameterReview ?? [])
            .Where(x => x.Decision is "increase" or "decrease")
            .Select(x => new Adjustment(x.Parameter, x.Decision, x.Strength, x.Reason, x.ContactRef))
            .ToArray();
        var explicitUpdates = choice.Updates ?? [];
        var mergedUpdates = explicitUpdates
            .Concat(reviewedUpdates.Where(review => !explicitUpdates.Any(existing =>
                existing.Parameter == review.Parameter && existing.ContactRef == review.ContactRef)))
            .ToArray();
        var appliedChoice = choice with { Updates = mergedUpdates };
        if (choice.ParameterReview is { Length: > 0 })
            tx.Add("parameter_review", new { choice.ParameterReview }, id, step.Id, cycle.DecisionEvent);
        var memory = await Memory.Apply(tx, step, bridge, applied ? appliedChoice : appliedChoice with { Updates = null, Memories = null, GeneratedDetails = null }, state,
            result?.ToolCallId ?? cycle.DecisionEvent);
        var info = JsonNode.Parse(state.StateJson)!.AsObject();
        var count = (info["steps"]?.GetValue<int>() ?? 0) + 1;
        var repeats = applied ? 0 : (info["failures"]?.GetValue<int>() ?? 0) + 1;
        if (bridge.MatchSession != null) info["match_session"] = bridge.MatchSession;
        info["steps"] = count;
        info["failures"] = repeats;
        if (applied)
        {
            state.BehaviorState = choice.Behavior!;
            agent.CurrentGoal = choice.Goal == null ? agent.CurrentGoal : Memory.Clean(choice.Goal);
            info["goal"] = agent.CurrentGoal;
        }
        state.Version++;
        state.UpdatedAtVirtual = tx.Now;
        state.StateJson = info.ToJsonString();
        session.Status = result?.Status switch { "stale_context" => "stale", "rejected" => "rejected", "failed" or "unknown" => "failed", _ => "completed" };
        session.ResultJson = Wire.Json(new { choice, result, cycle.Rounds });
        session.CompletedAtVirtual = tx.Now;
        var after = new { state.Version, state.BehaviorState, agent.CurrentGoal };
        var source = tx.Add("state_update", new { before, after, applied, choice.Reason, memory, count, repeats }, id, step.Id, memory);
        if (state.BehaviorState is "left" or "deleted" || count >= step.Settings.MaxSteps || repeats >= step.Settings.MaxRepeated)
        {
            await db.QueueEvents.Where(q => q.AgentId == id && (q.Status == QueueEventStatus.Pending || q.Status == QueueEventStatus.RetryScheduled))
                .ExecuteUpdateAsync(b => b.SetProperty(q => q.Status, QueueEventStatus.Cancelled));
            if (state.BehaviorState == "deleted") agent.LifecycleStatus = "deleted";
            tx.Add("agent_stopped", new { state.BehaviorState, count, repeats }, id, step.Id, source);
        }
        else
        {
            session.NextCheckAtVirtual = tx.Now.AddSeconds(applied ? choice.NextSeconds!.Value : 0);
            tx.Schedule(id, "agent_wake", source, session.NextCheckAtVirtual.Value, $"after:{step.Id}", new
            {
                previous = choice.FinalAction, status = result?.Status, error = result?.TechnicalCode, state.Version
            });
        }
        await tx.Release(lease, QueueEventStatus.Completed);
        return true;
    });

    static async Task Poll(Step step, TInterestBridge bridge)
    {
        var result = await bridge.Execute("poll", new("get_notifications", new() { ["limit"] = 100 }), step.Version);
        await step.Save(async tx =>
        {
            var id = step.Lease.AgentId;
            var state = await tx.Db.AgentStates.SingleAsync(s => s.AgentId == id);
            var data = JsonNode.Parse(state.StateJson)!;
            var known = data["notices"]?.AsArray().Select(n => n!.ToString()).ToHashSet() ?? [];
            var fresh = bridge.Signals.Where(n => !known.Contains(n.Id) &&
                (state.BehaviorState != "pause_platform" || n.Type is "mutual_like" or "message_received")).ToList();
            var interactive = fresh
                .Where(n => n.Origin == "human_operator" && n.Priority == "interactive")
                .ToList();
            if (result.Status == "succeeded")
            {
                data["notices"] = Wire.Node(bridge.Signals.Select(n => n.Id));
                state.StateJson = data.ToJsonString();
            }
            var wake = await tx.Db.QueueEvents.Where(q => q.AgentId == id && q.EventType == "agent_wake" && q.Status == QueueEventStatus.Pending)
                .OrderBy(q => q.ScheduledAt).FirstOrDefaultAsync();
            if (fresh.Count > 0 && wake != null)
            {
                var payload = JsonNode.Parse(wake.PayloadJson)!;
                payload["notifications"] = Wire.Node(fresh.Select(n => n.Data));
                if (interactive.Count > 0)
                {
                    payload["priority"] = "interactive";
                    payload["origin"] = "human_operator";
                    payload["wake_reason"] = interactive[0].WakeReason ?? "direct_message";
                }
                wake.PayloadJson = payload.ToJsonString();
                wake.ScheduledAt = wake.VirtualAt = tx.Now;
                wake.CausationEventId = (interactive.FirstOrDefault()?.Event) ?? fresh[0].Event;
            }
            else if (interactive.Count > 0)
            {
                // A running poll may be the only lease for this agent. Create
                // an immediate wake instead of waiting for the next poll cycle.
                var source = interactive[0].Event;
                tx.Schedule(id, "agent_wake", source, tx.Now, $"notification:{interactive[0].Id}", new
                {
                    notifications = interactive.Select(n => n.Data).ToArray(),
                    priority = "interactive",
                    origin = "human_operator",
                    wake_reason = interactive[0].WakeReason ?? "direct_message"
                });
            }
            var session = await tx.Db.DecisionSessions.SingleAsync(s => s.SessionId == step.Id);
            session.CompletedAtVirtual = tx.Now;
            session.Status = result.Status == "succeeded" ? "completed" : "failed";
            var due = tx.Now.AddSeconds(step.Settings.PollSeconds);
            tx.Schedule(id, "poll", result.ToolCallId, due, $"poll:{step.Id}");
            await tx.Release(step.Lease, QueueEventStatus.Completed);
            return true;
        });
    }
}
