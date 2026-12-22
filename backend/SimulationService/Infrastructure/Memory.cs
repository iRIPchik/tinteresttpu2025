using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure.Bridge;

namespace SimulationService.Infrastructure;

public sealed record MemoryItem(string Detail, string Summary, string Topic, string Sentiment, string? Person = null, int Version = 1, bool? Mine = null);
public static class Memory
{
    public static Weight Adjust(Weight current, Adjustment request, MemoryPolicy policy, double gain)
    {
        var up = request.Direction == "increase";
        var attenuation = Math.Pow(1 + current.Changes, -policy.DiminishingPower);
        var saturation = Math.Pow(up ? 1 - current.Value : current.Value, policy.SaturationPower);
        var delta = request.Strength * gain * attenuation * saturation;
        return current with { Value = Math.Clamp(current.Value + (up ? delta : -delta), current.Min, current.Max), Changes = current.Changes + 1 };
    }

    public static double Importance(string type, MemoryPolicy policy, Dictionary<string, Weight> values, double? relevance)
    {
        double V(string key) => values[key].Value;
        var context = (V("context_relevance") + V("emotional_impact") + V("goal_alignment") + V("novelty") + V("confirmation")) / 5;
        var score = (values.GetValueOrDefault("event." + type)?.Value ?? policy.Importance[type]) * V("user_sensitivity") * context * V("causal_discount");
        if (relevance.HasValue) score += (relevance.Value - score) * V("model_adjustment");
        return Math.Clamp(score, 0, 1);
    }

    public static async Task<JsonNode> Context(Step step, string? contact = null)
    {
        await using var db = step.Store.Open();
        var q = db.AgentMemories.AsNoTracking().Where(m => m.AgentId == step.Agent.AgentId);
        ContactMemory? peer = null;
        if (contact != null)
        {
            peer = await db.ContactMemories.AsNoTracking().SingleOrDefaultAsync(c => c.AgentId == step.Agent.AgentId && c.SiteUserId == contact, step.Ct);
            if (peer == null) return new JsonArray();
            q = q.Where(m => m.ContactKey == peer.ContactKey);
        }
        var policy = step.Config.Memory;
        var parameters = Wire.Read<Dictionary<string, Weight>>(step.Agent.State!.CoefficientsJson);
        var recent = await q.OrderByDescending(m => m.CreatedAtVirtual).Take(policy.MaxMemories * 8).ToListAsync(step.Ct);
        var important = await q.OrderByDescending(m => m.ImportanceScore).ThenByDescending(m => m.CreatedAtVirtual)
            .Take(policy.MaxMemories * 2).ToListAsync(step.Ct);
        var distance = new Dictionary<string, int>();
        var memories = recent.Concat(important).DistinctBy(m => m.MemoryId).OrderByDescending(m => m.CreatedAtVirtual).Select(m =>
        {
            var age = Math.Max(0, (step.Start - m.CreatedAtVirtual).TotalHours);
            var halfLife = m.MemoryType == "generated_personal_detail"
                ? policy.GeneratedDetailHalfLife ?? Math.Max(1, policy.HalfLifeHours / 4)
                : policy.HalfLifeHours;
            var decay = Math.Pow(0.5, age * parameters["time_decay"].Value / halfLife);
            if (m.ContactKey != null && m.MemoryType is "message_observed" or "message_sent")
            {
                int position = distance.GetValueOrDefault(m.ContactKey);
                distance[m.ContactKey] = position + 1;
                decay *= Math.Pow(0.5, position / (policy.MessageHalfLife ?? policy.RecentMessages));
            }
            var rank = (double)m.ImportanceScore * decay * parameters["retrieval_priority"].Value;
            var content = Wire.Read<MemoryItem>(m.ContentJson);
            var level = rank >= policy.DetailThreshold ? "detail" : rank >= policy.SummaryThreshold ? "summary" : "archive";
            return new { m, rank, content, level };
        }).GroupBy(x => new { x.m.ContactKey, x.m.MemoryType, x.content.Topic, x.content.Sentiment, x.content.Mine, x.level,
            window = x.m.CreatedAtVirtual.ToUnixTimeSeconds() / (60L * policy.GroupMinutes),
            meaning = x.level == "archive" ? x.content.Summary : x.m.MemoryId.ToString() })
            .OrderByDescending(g => g.Max(x => x.rank)).ThenByDescending(g => g.Max(x => x.m.CreatedAtVirtual))
            .Take(policy.MaxMemories).Select(g => new
            {
                kind = g.Key.MemoryType, g.Key.level, g.Key.Topic, g.Key.Mine, g.First().content.Person, count = g.Count(),
                last = g.Max(x => x.m.CreatedAtVirtual),
                text = g.Key.level == "detail" ? g.First().content.Detail : g.First().content.Summary
            });
        return Wire.Node(new { memories, relationship = peer == null ? null : Values(peer.RelationshipJson) });
    }
    public static Dictionary<string, double> Values(string json) => Wire.Read<Dictionary<string, Weight>>(json)
        .ToDictionary(k => k.Key, k => k.Value.Value);
    public static string Clean(string text) => Regex.Replace(text, @"\b(?:card|notification|cursor|conversation)_ref_\w+", "[contact]");
    static string Short(string text, int length) => text.Length <= length ? text : text[..(char.IsHighSurrogate(text[length - 1]) ? length - 1 : length)] + "…";
    static string Describe(string type, JsonNode n)
    {
        var data = n["visible"] ?? n;
        return type + ": " + string.Join(" ", new[] { "firstName", "nickname", "fromFirstName", "city", "bio", "state", "type", "evaluation", "reason", "text", "createdAt" }
            .Select(k => data[k]?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)));
    }
    public static async Task<Guid> Apply(Journal tx, Step step, TInterestBridge bridge, Choice choice, AgentState state, Guid cause)
    {
        var agent = step.Agent.AgentId;
        var policy = step.Config.Memory;
        var values = Wire.Read<Dictionary<string, Weight>>(state.CoefficientsJson);
        var peers = (await tx.Db.ContactMemories.Where(c => c.AgentId == agent).ToListAsync()).ToDictionary(c => c.SiteUserId);
        ContactMemory Peer(string id)
        {
            if (peers.TryGetValue(id, out var existing)) return existing;
            var peer = new ContactMemory { ContactKey = Guid.NewGuid().ToString("N"), SiteUserId = id, AgentId = agent,
                RelationshipJson = Wire.Json(values.Where(k => k.Key.StartsWith("contact.")).ToDictionary()) };
            tx.Db.ContactMemories.Add(peer);
            return peers[id] = peer;
        }
        var changes = new List<object>();
        var gain = values["state_update_gain"].Value;
        foreach (var request in choice.Updates ?? [])
        {
            if (!values.ContainsKey(request.Parameter) && request.ContactRef == null) continue;
            string? contact = request.ContactRef == null ? null : bridge.Get(request.ContactRef)?.Contact;
            if (request.ContactRef != null && contact == null) continue;
            var peer = contact == null ? null : Peer(contact);
            var target = peer == null ? values : Wire.Read<Dictionary<string, Weight>>(peer.RelationshipJson);
            if (!target.TryGetValue(request.Parameter, out var before)) continue;
            var after = target[request.Parameter] = Adjust(before, request, policy, gain);
            if (peer != null) peer.RelationshipJson = Wire.Json(target);
            changes.Add(new { request, before, after });
        }
        state.CoefficientsJson = Wire.Json(values);
        var facts = await tx.Db.Events.Where(e => e.SessionId == step.Id && Experiment.Signals.Contains(e.EventType)).OrderBy(e => e.SequenceNo).ToListAsync();
        var sources = new List<Guid>();
        foreach (var fact in facts)
        {
            var item = Wire.Read<Fact>(fact.PayloadJson);
            var peer = item.Contact == null ? null : Peer(item.Contact);
            var insight = choice.Memories?.FirstOrDefault(m => m.SourceRef == item.Source);
            var score = Importance(fact.EventType, policy, values, insight?.Relevance);
            var detail = Clean(Describe(fact.EventType, item.Data));
            var summary = Short(Clean(insight?.Summary ?? detail), policy.SummaryChars);
            var person = bridge.Get(item.Source ?? "")?.Visible?["firstName"]?.ToString() ?? item.Data["peer"]?["firstName"]?.ToString();
            if (peer != null)
            {
                var previous = JsonNode.Parse(peer.SummaryJson)!;
                person ??= previous["person"]?.ToString();
                peer.SummaryJson = Wire.Json(new { person, summary, insight?.Topic });
                peer.LastSeenVirtual = fact.OccurredAtVirtual;
            }
            tx.Db.AgentMemories.Add(new AgentMemory { MemoryId = Guid.NewGuid(), AgentId = agent, ContactKey = peer?.ContactKey,
                SourceEventId = fact.EventId, MemoryType = fact.EventType, CreatedAtVirtual = fact.OccurredAtVirtual,
                ImportanceScore = (decimal)score, ContentJson = Wire.Json(new MemoryItem(detail, summary,
                    Clean(insight?.Topic ?? fact.EventType), Clean(insight?.Sentiment ?? "neutral"), person, Mine: item.Data["mine"]?.GetValue<bool>())) });
            sources.Add(fact.EventId);
        }
        foreach (var detail in choice.GeneratedDetails ?? [])
        {
            var clean = Clean(detail.Summary);
            tx.Db.AgentMemories.Add(new AgentMemory
            {
                MemoryId = Guid.NewGuid(),
                AgentId = agent,
                SourceEventId = cause,
                MemoryType = "generated_personal_detail",
                CreatedAtVirtual = tx.Now,
                // Synthetic details are useful for conversation, but decay faster
                // and never receive the importance of a site observation.
                ImportanceScore = (decimal)Math.Clamp(
                    detail.Relevance * values["model_adjustment"].Value * 0.6, 0, 0.45),
                ContentJson = Wire.Json(new MemoryItem(
                    clean,
                    Short(clean, policy.SummaryChars),
                    Clean(detail.Topic),
                    Clean(detail.Sentiment ?? "neutral"),
                    Mine: true))
            });
            sources.Add(cause);
        }
        return tx.Add("memory_update", new { sources, changes }, agent, step.Id, cause);
    }
}
