using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure;
using SimulationService.Infrastructure.Bridge;
using System.Text.Json.Nodes;

namespace SimulationService.Application;

public sealed class Deliberation(Step step, TInterestBridge bridge, ModelAdapter model)
{
    readonly List<object> positions = [];
    readonly Dictionary<string, int> repeats = [];
    readonly HashSet<string> heard = [];
    readonly Dictionary<string, int> toolCounts = [];
    readonly System.Diagnostics.Stopwatch elapsed = System.Diagnostics.Stopwatch.StartNew();
    int observations;
    Guid? round;
    bool CanObserve => observations < step.Settings.MaxObservations && model.Count + 2 < step.Settings.MaxRoleCalls;
    bool Allowed(string name) => toolCounts.GetValueOrDefault(name) < (step.Config.Tools[name].MaxCalls ?? int.MaxValue);
    bool CanDiscuss => repeats.Values.All(n => n < step.Settings.MaxRepeated);
    bool FinalOnly => !CanObserve || !CanDiscuss || model.Count + 4 >= step.Settings.MaxRoleCalls;
    public string? First { get; private set; }
    public string? Second { get; private set; }
    public int Rounds { get; private set; }
    public Guid DecisionEvent { get; private set; }

    JsonNode Context(string stage)
    {
        var tools = bridge.Available.Where(k => Allowed(k) && k != "mark_candidate_viewed" &&
            (stage != "final" || Catalog.Writes.Contains(k)) && (stage != "motive" || !Catalog.Writes.Contains(k)))
            .Select(k => new { name = k, arguments = Catalog.Fields[k], write = Catalog.Writes.Contains(k), help = step.Config.Tools[k] });
        return Wire.Node(new { snapshot = JsonNode.Parse(step.Session.ContextJson), untrusted_content = step.Observations,
            available_tools = tools, positions, pending_cards = bridge.Pending, rounds = Rounds,
            observations_left = step.Settings.MaxObservations - observations, limit_reached = stage == "final" });
    }

    static bool Text(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 2000;
    bool Valid(Choice c, string stage)
    {
        if (!Text(c.Reason) || c.Confidence is < 0 or > 1 || c.Uncertainty is < 0 or > 1) return false;
        if (c.FinalAction == "send_message"
            ? !Text(c.Text) || ConversationPolicy.ContainsRealMeetingReference(c.Text)
            : c.Text != null) return false;
        if (c.FirstRole != null && stage != "route" ||
            c.Proposal != null && stage != "motive" || c.Assessments != null && stage != "assess" ||
            c.RequestedRole != null && stage != "choose") return false;
        if (c.Observation is { } read && (stage is not ("choose" or "motive") || !CanObserve || !Catalog.Valid(read) ||
            Catalog.Writes.Contains(read.ToolName) || !bridge.Available.Contains(read.ToolName) || !Allowed(read.ToolName))) return false;
        if (c.FinalAction == null)
        {
            if (c.Arguments != null || c.Behavior != null || c.NextSeconds != null || c.Updates != null || c.Memories != null || c.Goal != null) return false;
            return stage switch
            {
                "route" => c.FirstRole is "approach" or "avoidance",
                "motive" => Text(c.Proposal),
                "assess" => c.Assessments is { } cards && cards.Length == bridge.Pending.Count &&
                    cards.All(a => a != null && Text(a.Evaluation) && Text(a.Reason) && bridge.Pending.Contains(a.CardRef)) &&
                    cards.DistinctBy(a => a.CardRef).Count() == cards.Length,
                "choose" => c.Observation != null ? c.RequestedRole == null : c.RequestedRole is "approach" or "avoidance" &&
                    (heard.Count == 2 || !heard.Contains(c.RequestedRole)),
                _ => false
            };
        }
        if (stage is not ("choose" or "final") || c.Observation != null || c.RequestedRole != null || !Experiment.Behaviors.Contains(c.Behavior)) return false;
        if (c.Behavior is not ("left" or "deleted") && c.NextSeconds is not (>= 0 and <= 31536000)) return false;
        if (c.FinalAction == "wait") { if (c.Arguments?.Count > 0) return false; }
        else if (c.Arguments == null || !Catalog.Writes.Contains(c.FinalAction) || !bridge.Available.Contains(c.FinalAction) ||
            !Catalog.Valid(new(c.FinalAction, c.Arguments))) return false;
        var seen = new HashSet<(string, string?)>();
        foreach (var update in c.Updates ?? [])
        {
            if (update == null || !seen.Add((update.Parameter, update.ContactRef)) || !Memory.Values(step.Agent.State!.CoefficientsJson).ContainsKey(update.Parameter) ||
                update.Direction is not ("increase" or "decrease") || update.Strength is < 0 or > 1 || !Text(update.Reason) ||
                update.Parameter.StartsWith("contact.") != (update.ContactRef != null) ||
                (update.ContactRef != null && bridge.Get(update.ContactRef)?.Contact == null)) return false;
        }
        return (c.Memories ?? []).All(m => m != null && bridge.Get(m.SourceRef)?.Contact != null && Text(m.Summary) && Text(m.Topic) && Text(m.Sentiment) && m.Relevance is >= 0 and <= 1);
    }
    Task<Choice> Ask(string role, string stage, Func<Task>? onExposure = null) =>
        model.Complete(role, stage, Context(stage), c => Valid(c, stage), round, onExposure);

    async Task Observe(ToolIntent intent)
    {
        var key = "observe_" + ++observations;
        toolCounts[intent.ToolName] = toolCounts.GetValueOrDefault(intent.ToolName) + 1;
        var signature = Wire.Json(intent);
        repeats[signature] = repeats.GetValueOrDefault(signature) + 1;
        await step.Record(key, "observation_requested", new { intent, round, observations });
        var result = await bridge.Execute(key, intent, step.Version);
        step.Observations.Add(Wire.Node(new { intent.ToolName, result.Status, result.Data, result.TechnicalCode }));
        if (bridge.Pending.Count == 0) return;
        async Task Expose()
        {
            foreach (var card in bridge.Pending)
            {
                var target = bridge.Get(card)!;
                target.Exposure = await step.Record(card + ":exposed", "card_exposed", new { card, model.LastCall }, target.Exposure, target.Id, card);
            }
        }
        var evaluation = await Ask("decision", "assess", onExposure: Expose);
        foreach (var item in evaluation.Assessments!)
        {
            var target = bridge.Get(item.CardRef)!;
            target.Exposure = await step.Record(item.CardRef + ":attention", "attention_decision", item, target.Exposure, target.Id, item.CardRef);
            var viewed = await bridge.Execute("view_" + item.CardRef, new("mark_candidate_viewed", new() { ["card_ref"] = item.CardRef }), step.Version);
            if (viewed.Status != "succeeded") throw new InvalidDataException("view_not_confirmed");
        }
        positions.Add(new { stage = "assess", evaluation.Assessments });
    }
    async Task Motive(string role)
    {
        var opinion = await Ask(role, "motive");
        heard.Add(role);
        positions.Add(new { role, opinion });
        if (opinion.Observation != null) await Observe(opinion.Observation);
    }
    public async Task<(Choice, ToolResult?)> Run()
    {
        var route = await Ask("decision", "route");
        First = route.FirstRole!;
        await Motive(First);
        Choice choice;
        while (true)
        {
            var limit = FinalOnly || Rounds >= step.Settings.MaxRounds || elapsed.Elapsed.TotalSeconds >= step.Settings.MaxWallSeconds;
            var stage = limit ? "final" : "choose";
            choice = await Ask("decision", stage);
            if (choice.FinalAction != null) break;
            if (choice.Observation != null) { await Observe(choice.Observation); continue; }
            var requested = choice.RequestedRole!;
            if (heard.Count == 1)
            {
                Second = requested;
                await Motive(requested);
                continue;
            }
            Rounds++;
            round = await step.Save(async tx =>
            {
                var existing = await tx.Db.DecisionRounds.SingleOrDefaultAsync(r => r.SessionId == step.Id && r.RoundNumber == Rounds);
                if (existing != null) return existing.RoundId;
                var row = new DecisionRound { RoundId = Guid.NewGuid(), SessionId = step.Id, RoundNumber = Rounds, StartedAtVirtual = tx.Now };
                tx.Db.DecisionRounds.Add(row);
                return row.RoundId;
            });
            positions.Add(new { request = choice.Reason, role = requested });
            await Motive(requested);
            if (!FinalOnly) await Motive(requested == "approach" ? "avoidance" : "approach");
            await step.Save(async tx =>
            {
                var row = await tx.Db.DecisionRounds.SingleAsync(r => r.RoundId == round);
                row.SummaryJson = Wire.Json(new { choice.Reason, proposals = positions.TakeLast(2), observations });
                row.ConsensusStatus = "reviewed";
                row.CompletedAtVirtual ??= tx.Now;
                return true;
            });
            round = null;
        }
        DecisionEvent = await step.Record("final_choice", "decision", new { choice.FinalAction, choice.Reason, choice.Confidence, model.LastCall });
        await step.Save(async tx =>
        {
            var s = await tx.Db.DecisionSessions.SingleAsync(x => x.SessionId == step.Id);
            s.Status = "ready_to_execute";
            s.FirstRole = First;
            s.RequestedRole = Second;
            s.DebateRequired = Rounds > 0;
            s.SelectedAction = choice.FinalAction;
            s.Uncertainty = choice.Uncertainty;
            s.ResultJson = Wire.Json(choice);
            return true;
        });
        if (choice.FinalAction == "wait") return (choice, null);
        var result = await bridge.Execute("final", new(choice.FinalAction!, choice.Arguments!), step.Version, choice.Text);
        return (choice, result);
    }
}
