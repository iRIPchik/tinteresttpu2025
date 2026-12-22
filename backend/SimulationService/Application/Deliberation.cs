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
    readonly List<object> debateMessages = [];
    readonly Dictionary<string, int> repeats = [];
    readonly HashSet<string> heard = [];
    readonly Dictionary<string, int> toolCounts = [];
    readonly List<ParameterReview> carriedParameterReviews = [];
    readonly List<GeneratedDetail> carriedGeneratedDetails = [];
    readonly System.Diagnostics.Stopwatch elapsed = System.Diagnostics.Stopwatch.StartNew();
    int observations;
    int cardsSeen;
    Guid? round;
    bool CanObserve => observations < step.Settings.MaxObservations &&
        cardsSeen < step.Settings.MaxCardsPerSession && model.Count + 2 < step.Settings.MaxRoleCalls;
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
        var coefficients = Memory.Values(step.Agent.State!.CoefficientsJson);
        var sessionParameters = coefficients.Where(x => x.Key.StartsWith("session."))
            .ToDictionary(x => x.Key, x => x.Value);
        return Wire.Node(new { snapshot = JsonNode.Parse(step.Session.ContextJson), untrusted_content = step.Observations,
            available_tools = tools, positions, debate_messages = debateMessages,
            pending_cards = bridge.Pending, rounds = Rounds, cards_seen = cardsSeen,
            session_parameters = sessionParameters,
            observations_left = step.Settings.MaxObservations - observations, limit_reached = stage == "final" });
    }

    static bool Text(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 4000;
    static bool MessageText(string? text) => !string.IsNullOrWhiteSpace(text) && text.Length <= 2000;
    // Only controlled diagnostics go back to the model. Never quote rejected content.
    string? ValidationError(Choice c, string stage)
    {
        if (!Text(c.Reason)) return "reason: provide a nonblank explanation up to 4000 characters.";
        if (c.Confidence is < 0 or > 1) return "confidence: expected a number in [0,1].";
        if (c.Uncertainty is < 0 or > 1) return "uncertainty: expected a number in [0,1].";
        if (c.FinalAction == "send_message")
        {
            if (!MessageText(c.Text)) return "text: send_message requires a nonblank top-level string up to 2000 characters.";
            if (ConversationPolicy.ContainsRealMeetingReference(c.Text)) return "text: keep the conversation online; no real meetings.";
        }
        else if (c.Text != null) return "text: omit unless final_action is send_message.";
        if (c.FirstRole != null && stage != "route") return "first_role: only allowed at route.";
        if (c.Proposal != null && stage != "motive") return "proposal: only allowed at motive.";
        if (c.Assessments != null && stage != "assess") return "assessments: only allowed at assess.";
        if (c.RequestedRole != null && stage != "choose") return "requested_role: only allowed at choose.";
        if (c.Position != null && stage != "debate") return "position: only allowed at debate.";
        if (c.Consensus != null && stage != "debate") return "consensus: only allowed at debate.";
        if (c.NeedsSecondOpinion != null && stage is not ("motive" or "choose" or "debate"))
            return "needs_second_opinion: only allowed at motive, choose or debate.";
        if (c.Observation is { } read)
        {
            if (stage is not ("choose" or "motive" or "debate") || !CanObserve)
                return "observation: not allowed at this step.";
            if (Catalog.Writes.Contains(read.ToolName) || !bridge.Available.Contains(read.ToolName) || !Allowed(read.ToolName))
                return "observation.tool_name: choose a read-only tool from available_tools.";
            if (!Catalog.Valid(read)) return "observation.arguments: match the tool's required fields and limits in available_tools.";
        }
        if (c.FinalAction == null)
        {
            if (c.Arguments != null || c.Behavior != null || c.NextSeconds != null || c.Updates != null ||
                c.Memories != null || c.Goal != null)
                return "Without final_action omit top-level arguments, behavior, next_seconds, updates, memories and goal. Put read arguments inside observation.";
            if (stage == "route" && (c.ParameterReview != null || c.GeneratedDetails != null))
                return "parameter_review and generated_details are not allowed at route.";
            if (stage == "debate" && debateMessages.Count >= step.Settings.MaxDebateMessages + 1)
                return "final_action: the last debate message must resolve the action or wait.";
            return stage switch
            {
                "route" => c.FirstRole is "approach" or "avoidance" ? null : "first_role: choose approach or avoidance.",
                "motive" => Text(c.Proposal) ? null : "proposal: provide nonblank text up to 2000 characters.",
                "assess" => c.Assessments is { } cards && cards.Length == bridge.Pending.Count &&
                    cards.All(a => a != null && Text(a.Evaluation) && Text(a.Reason) && bridge.Pending.Contains(a.CardRef)) &&
                    cards.DistinctBy(a => a.CardRef).Count() == cards.Length ? null :
                    "assessments: include each pending card_ref exactly once with nonblank evaluation and reason.",
                "choose" when c.Observation != null => c.RequestedRole == null ? null : "Choose only one of observation and requested_role.",
                "choose" => c.RequestedRole is "approach" or "avoidance" && (heard.Count == 2 || !heard.Contains(c.RequestedRole))
                    ? null : "Choose observation, final_action, or requested_role (the unheard motive first).",
                "debate" => c.Position is "agree" or "disagree" or "compromise" or "need_information"
                    ? null : "position: choose agree, disagree, compromise or need_information.",
                _ => "final_action: select an available write tool or wait."
            };
        }
        if (stage is not ("choose" or "final" or "debate"))
            return "final_action: only allowed at choose, debate or final.";
        if (c.Observation != null || c.RequestedRole != null)
            return "final_action: omit observation and requested_role.";
        if (!Experiment.Behaviors.Contains(c.Behavior)) return "behavior: required with final_action; select a listed behavior.";
        if (c.Behavior is not ("left" or "deleted") && c.NextSeconds is not (>= 0 and <= 31536000))
            return "next_seconds: provide an integer between 0 and 31536000.";
        if (c.FinalAction == "wait")
        {
            if (c.Arguments?.Count > 0) return "arguments: use {} for wait.";
        }
        else if (!Catalog.Writes.Contains(c.FinalAction) || !bridge.Available.Contains(c.FinalAction))
            return "final_action: choose wait or an available write tool. Use observation for reads.";
        else if (c.Arguments == null || !Catalog.Valid(new(c.FinalAction, c.Arguments)))
            return "arguments: use only the fields and values specified for this write tool in available_tools.";
        var seen = new HashSet<(string, string?)>();
        var parameters = Memory.Values(step.Agent.State!.CoefficientsJson);
        foreach (var update in c.Updates ?? [])
        {
            if (update == null || !parameters.ContainsKey(update.Parameter)) return "updates.parameter: choose a key from snapshot.adjustable.";
            if (!seen.Add((update.Parameter, update.ContactRef))) return "updates: only one change per parameter and contact.";
            if (update.Direction is not ("increase" or "decrease")) return "updates.direction: expected increase or decrease.";
            if (update.Strength is < 0 or > 1) return "updates.strength: expected a number in [0,1].";
            if (!Text(update.Reason)) return "updates.reason: provide nonblank text up to 4000 characters.";
            if (update.Parameter.StartsWith("contact.") != (update.ContactRef != null) ||
                (update.ContactRef != null && bridge.Get(update.ContactRef)?.Contact == null))
                return "updates.contact_ref: provide a current contact reference only for contact.* parameters, or omit the update.";
        }
        foreach (var memory in c.Memories ?? [])
        {
            if (memory == null || bridge.Get(memory.SourceRef)?.Contact == null)
                return "memories.source_ref: use a current reference with a known contact or omit the memory.";
            if (!Text(memory.Summary) || !Text(memory.Topic) || !Text(memory.Sentiment) || memory.Relevance is < 0 or > 1)
                return "memories: provide summary, topic, sentiment as nonblank strings and relevance in [0,1].";
        }
        foreach (var review in c.ParameterReview ?? [])
        {
            if (review == null || !parameters.ContainsKey(review.Parameter))
                return "parameter_review.parameter: choose a key from snapshot.adjustable.";
            if (review.Decision is not ("keep" or "increase" or "decrease"))
                return "parameter_review.decision: expected keep, increase or decrease.";
            if (review.Strength is < 0 or > 1 || !Text(review.Reason))
                return "parameter_review: provide strength in [0,1] and a nonblank reason up to 4000 characters.";
            if (review.Parameter.StartsWith("contact.") != (review.ContactRef != null) ||
                (review.ContactRef != null && bridge.Get(review.ContactRef)?.Contact == null))
                return "parameter_review.contact_ref: provide a current contact reference only for contact.* parameters.";
        }
        foreach (var detail in c.GeneratedDetails ?? [])
        {
            if (detail == null || !Text(detail.Summary) || !Text(detail.Topic) ||
                detail.Relevance is < 0 or > 1 ||
                (detail.Sentiment != null && !Text(detail.Sentiment)))
                return "generated_details: provide summary, topic and optional sentiment up to 4000 characters, relevance in [0,1].";
        }
        return null;
    }
    async Task<Choice> Ask(string role, string stage, Func<Task>? onExposure = null)
    {
        var choice = await model.Complete(role, stage, Context(stage), c => ValidationError(c, stage), round, onExposure);
        choice = SanitizeMetadata(choice);
        if (choice.ParameterReview is { Length: > 0 })
            carriedParameterReviews.AddRange(choice.ParameterReview);
        if (choice.GeneratedDetails is { Length: > 0 })
            carriedGeneratedDetails.AddRange(choice.GeneratedDetails);
        return choice;
    }

    Choice SanitizeMetadata(Choice choice)
    {
        var parameters = Memory.Values(step.Agent.State!.CoefficientsJson);
        bool ValidParameter(string parameter, string? contactRef) =>
            parameters.ContainsKey(parameter) &&
            (!parameter.StartsWith("contact.", StringComparison.Ordinal)
                ? contactRef == null
                : contactRef != null && bridge.Get(contactRef)?.Contact != null);
        var reviews = choice.ParameterReview?.Where(x => ValidParameter(x.Parameter, x.ContactRef)).ToArray();
        var updates = choice.Updates?.Where(x => ValidParameter(x.Parameter, x.ContactRef)).ToArray();
        return choice with
        {
            ParameterReview = reviews is { Length: > 0 } ? reviews : null,
            Updates = updates is { Length: > 0 } ? updates : null
        };
    }

    Choice CarryForward(Choice choice)
    {
        var reviews = (choice.ParameterReview ?? [])
            .Concat(carriedParameterReviews)
            .GroupBy(x => (x.Parameter, x.ContactRef))
            .Select(g => g.Last())
            .ToArray();
        var details = (choice.GeneratedDetails ?? [])
            .Concat(carriedGeneratedDetails)
            .GroupBy(x => (x.Summary, x.Topic, x.Sentiment))
            .Select(g => g.Last())
            .ToArray();
        return choice with
        {
            ParameterReview = reviews.Length == 0 ? null : reviews,
            GeneratedDetails = details.Length == 0 ? null : details
        };
    }

    async Task Observe(ToolIntent intent, string requestedBy)
    {
        var key = "observe_" + ++observations;
        toolCounts[intent.ToolName] = toolCounts.GetValueOrDefault(intent.ToolName) + 1;
        var signature = Wire.Json(intent);
        var repeatCount = repeats.GetValueOrDefault(signature) + 1;
        repeats[signature] = repeatCount;
        await step.Record(key, "observation_requested", new { intent, round, observations });
        if (repeatCount > step.Settings.MaxRepeatedIntent)
        {
            step.Observations.Add(Wire.Node(new
            {
                intent.ToolName,
                status = "rejected",
                TechnicalCode = "repeated_intent"
            }));
            await step.Record(key + ":loop", "loop_suspected", new { intent, repeatCount });
            return;
        }
        var result = await bridge.Execute(key, intent, step.Version);
        step.Observations.Add(Wire.Node(new { intent.ToolName, result.Status, result.Data, result.TechnicalCode }));
        if (bridge.Pending.Count == 0) return;
        cardsSeen += bridge.Pending.Count;
        if (cardsSeen > step.Settings.MaxCardsPerSession)
            throw new StopStepException();
        async Task Expose()
        {
            foreach (var card in bridge.Pending)
            {
                var target = bridge.Get(card)!;
                target.Exposure = await step.Record(card + ":exposed", "card_exposed", new { card, model.LastCall }, target.Exposure, target.Id, card);
            }
        }
        // The role that requested the observation receives and evaluates its result.
        // The decision role still controls the eventual write, but it does not
        // replace the motive's perception of the cards it asked to inspect.
        var evaluation = await Ask(requestedBy, "assess", onExposure: Expose);
        foreach (var item in evaluation.Assessments!)
        {
            var target = bridge.Get(item.CardRef)!;
            target.Exposure = await step.Record(item.CardRef + ":attention", "attention_decision", item, target.Exposure, target.Id, item.CardRef);
            var viewed = await bridge.Execute("view_" + item.CardRef, new("mark_candidate_viewed", new() { ["card_ref"] = item.CardRef }), step.Version);
            if (viewed.Status != "succeeded") throw new InvalidDataException("view_not_confirmed");
        }
        positions.Add(new { stage = "assess", requested_by = requestedBy, evaluation.Assessments });
    }
    async Task<Choice> Motive(string role)
    {
        var opinion = await Ask(role, "motive");
        heard.Add(role);
        positions.Add(new { role, opinion });
        if (opinion.Observation != null)
        {
            await Observe(opinion.Observation, role);
            // Return the result to the same motive that requested the data.
            opinion = await Ask(role, "motive");
            positions.Add(new { role, follow_up = true, opinion });
        }
        return opinion;
    }

    bool NeedsSecondOpinion(Choice opinion) =>
        opinion.NeedsSecondOpinion == true ||
        opinion.Confidence < step.Settings.DebateConfidenceThreshold ||
        opinion.Uncertainty > step.Settings.DebateUncertaintyThreshold;

    async Task<Guid> OpenRound(string reason)
    {
        Rounds++;
        return await step.Save(async tx =>
        {
            var existing = await tx.Db.DecisionRounds.SingleOrDefaultAsync(
                r => r.SessionId == step.Id && r.RoundNumber == Rounds);
            if (existing != null) return existing.RoundId;
            var row = new DecisionRound
            {
                RoundId = Guid.NewGuid(),
                SessionId = step.Id,
                RoundNumber = Rounds,
                StartedAtVirtual = tx.Now,
                SummaryJson = Wire.Json(new { reason })
            };
            tx.Db.DecisionRounds.Add(row);
            return row.RoundId;
        });
    }

    async Task<Choice> Debate(string firstRole, Choice first, string secondRole, Choice second)
    {
        round = await OpenRound("second_opinion");
        debateMessages.Add(new { role = firstRole, kind = "initial", choice = first });
        debateMessages.Add(new { role = secondRole, kind = "initial", choice = second });

        Choice? last = null;
        for (var message = 0; message < step.Settings.MaxDebateMessages; message++)
        {
            var role = message % 2 == 0 ? firstRole : secondRole;
            var response = await Ask(role, "debate");
            last = response;
            debateMessages.Add(new { role, message = message + 1, choice = response });

            if (response.Observation != null)
            {
                await Observe(response.Observation, role);
                continue;
            }

            if (response.FinalAction != null)
                break;
        }

        if (last == null)
            throw new InvalidDataException("debate_without_response");

        await step.Save(async tx =>
        {
            var row = await tx.Db.DecisionRounds.SingleAsync(r => r.RoundId == round);
            row.SummaryJson = Wire.Json(new
            {
                messages = debateMessages,
                observations,
                consensus = last.Consensus ?? "unresolved",
                final_action = last.FinalAction
            });
            row.ConsensusStatus = last.Consensus switch
            {
                "reached" => "agreed",
                "compromise" => "compromise",
                _ when last.FinalAction != null => "resolved",
                _ => "unresolved"
            };
            row.CompletedAtVirtual ??= tx.Now;
            return true;
        });
        round = null;
        return CarryForward(last);
    }

    public async Task<(Choice, ToolResult?)> Run()
    {
        var route = await Ask("decision", "route");
        First = route.FirstRole!;
        var firstOpinion = await Motive(First);
        Choice choice;

        if (NeedsSecondOpinion(firstOpinion))
        {
            Second = First == "approach" ? "avoidance" : "approach";
            var secondOpinion = await Motive(Second);
            choice = await Debate(First, firstOpinion, Second, secondOpinion);
        }
        else
        {
            choice = null!;
        }

        while (true)
        {
            if (choice?.FinalAction != null) break;
            var limit = FinalOnly || Rounds >= step.Settings.MaxRounds || elapsed.Elapsed.TotalSeconds >= step.Settings.MaxWallSeconds;
            var stage = limit ? "final" : "choose";
            choice = await Ask("decision", stage);
            if (choice.FinalAction != null) break;
            if (choice.Observation != null) { await Observe(choice.Observation, "decision"); continue; }
            var requested = choice.RequestedRole!;
            Second = requested;
            positions.Add(new { request = choice.Reason, role = requested });
            var secondOpinion = await Motive(requested);
            choice = await Debate(First, firstOpinion, Second, secondOpinion);
        }
        choice = CarryForward(choice);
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
