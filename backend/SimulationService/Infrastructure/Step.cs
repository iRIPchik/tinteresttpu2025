using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;

namespace SimulationService.Infrastructure;

public sealed record Fact(string Key, JsonNode Data, string? Contact = null, string? Source = null);
public sealed class Step(Store store, Lease lease, Manifest manifest, SimulationAgent agent, DecisionSession session, CancellationToken ct)
{
    public Store Store => store;
    public Lease Lease => lease;
    public Manifest Manifest => manifest;
    public Experiment Config => manifest.Config;
    public Settings Settings => Config.Settings;
    public SimulationAgent Agent => agent;
    public DecisionSession Session => session;
    public CancellationToken Ct => ct;
    public DateTimeOffset Start => session.StartedAtVirtual;
    public int Version => agent.State!.Version;
    public Guid Id => session.SessionId;
    public Guid Trigger => session.TriggerEventId;
    public Dictionary<string, Guid> Recorded { get; } = [];
    public List<JsonNode> Observations { get; } = [];
    public Task<T> Save<T>(Func<Journal, Task<T>> action, bool allowPaused = false) =>
        store.Write(lease.RunId, action, allowPaused ? CancellationToken.None : ct, lease, allowPaused);

    public async Task<Guid> Record(string key, string kind, object data, Guid? cause = null, string? contact = null, string? source = null)
    {
        if (Recorded.TryGetValue(key, out var previous)) return previous;
        var payload = new Fact(key, Wire.Node(data), contact, source);
        var id = await Save(tx => Task.FromResult(tx.Add(kind, payload, lease.AgentId, Id, cause ?? Trigger)));
        Recorded[key] = id;
        return id;
    }

    public async Task Restore()
    {
        await using var db = store.Open();
        var facts = await db.Events.AsNoTracking().Where(e => e.SessionId == Id).Select(e => new { e.EventId, e.PayloadJson }).ToListAsync(ct);
        foreach (var fact in facts)
            if (JsonNode.Parse(fact.PayloadJson)?["key"]?.ToString() is { } k) Recorded[k] = fact.EventId;
    }
}
