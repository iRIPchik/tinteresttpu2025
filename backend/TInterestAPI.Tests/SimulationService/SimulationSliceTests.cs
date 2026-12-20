using Microsoft.EntityFrameworkCore;
using SimulationService.Application;
using SimulationService;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure;
using SimulationService.Infrastructure.Bridge;
using Testcontainers.PostgreSql;
using Xunit;

namespace TInterestAPI.Tests.SimulationService;

public sealed class SimulationDb : IAsyncLifetime, IDbContextFactory<SimulationDbContext>
{
    readonly PostgreSqlContainer pg = new PostgreSqlBuilder("postgres:16-alpine").Build();
    public SimulationDbContext CreateDbContext() => new(new DbContextOptionsBuilder<SimulationDbContext>().UseNpgsql(pg.GetConnectionString()).Options);
    public async Task InitializeAsync()
    {
        await pg.StartAsync();
        await using var db = CreateDbContext();
        await db.Database.MigrateAsync();
        Assert.False(db.Database.HasPendingModelChanges());
    }
    public Task DisposeAsync() => pg.DisposeAsync().AsTask();
}
public sealed class TestClock : TimeProvider
{
    public DateTimeOffset Time = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Time;
}
public sealed partial class SimulationSliceTests : IClassFixture<SimulationDb>, IDisposable
{
    readonly Store store;
    readonly TestClock clock = new();
    readonly QueueService queue;
    readonly Scenario site = new();
    readonly SimulationController controller;
    readonly HttpClient http;
    readonly Experiment config;
    public SimulationSliceTests(SimulationDb db)
    {
        store = new Store(db, clock);
        queue = new QueueService(store);
        http = new HttpClient(site);
        controller = new SimulationController(store, new TokenCache(), http);
        var name = "TEST_SIM_" + Guid.NewGuid().ToString("N").ToUpperInvariant();
        Environment.SetEnvironmentVariable(name, "mock-key");
        Environment.SetEnvironmentVariable(name + "_ACCOUNT", """{"email":"test@example.invalid","password":"mock-password"}""");
        var weights = Experiment.Factors.Append("contact.trust").ToDictionary(k => k, k => new Weight(0.8, 0, 1));
        config = new(new Settings("test", "mock", "https://llm.invalid/completions", name, "https://site.invalid", "https://messenger.invalid",
            "https://notices.invalid", 5000000, 1000, 2000, RetryDelayMs: 0),
            [new Persona("actor-id", name + "_ACCOUNT", new() { ["name"] = "Test" }, "test", new())],
            Experiment.RoleNames.ToDictionary(k => k, k => new Role(k, "test")),
            Catalog.Fields.Keys.ToDictionary(k => k, k => new ToolDescription(k, "test")),
            new MemoryPolicy(Experiment.Signals.ToDictionary(k => k, k => 0.8), weights, 1, 1, 12, 0.7, 0.3, 60, 10, 5, 80));
    }
    public void Dispose()
    {
        Environment.SetEnvironmentVariable(config.Settings.KeyRef, null);
        Environment.SetEnvironmentVariable(config.Agents[0].SecretRef, null);
        http.Dispose();
    }
    async Task<Lease> Claim(Guid run) => Assert.IsType<Lease>(await queue.Claim(run, 10));

    [Fact]
    public async Task Claim_is_exclusive_recovers_expired_owner_and_freezes_time()
    {
        var run = await store.Create(config);
        clock.Time = clock.Time.AddMinutes(1);
        var claims = await Task.WhenAll(Enumerable.Range(0, 8).Select(_ => queue.Claim(run, 10)));
        var owner = Assert.Single(claims.OfType<Lease>());
        clock.Time = clock.Time.AddMinutes(3);
        await queue.Recover(run);
        var next = await Claim(run);
        Assert.NotEqual(owner.Owner, next.Owner);
        await Assert.ThrowsAsync<StopStepException>(() => controller.Handle(owner));
        await store.Control(run, "pause");
        await queue.Interrupt(next, new StopStepException());
        await queue.Recover(run);
        var checkpoint = clock.Time;
        clock.Time = clock.Time.AddDays(1);
        Assert.Null(await queue.Claim(run, 10));
        await store.Control(run, "resume");
        await using var db = store.Open();
        Assert.Equal(checkpoint, store.Now(await db.Runs.SingleAsync(r => r.RunId == run)));
        Assert.Equal(next.TaskId, (await Claim(run)).TaskId);
    }
    [Fact]
    public async Task Provider_failure_six_attempts_then_resume_same_session()
    {
        site.Mode = "provider_error";
        var run = await store.Create(config);
        var lease = await Claim(run);
        var failure = await Assert.ThrowsAsync<StopStepException>(() => controller.Handle(lease));
        await queue.Interrupt(lease, failure);
        await queue.Recover(run);
        await using var db = store.Open();
        var paused = await db.Runs.AsNoTracking().SingleAsync(r => r.RunId == run);
        Assert.Equal(RunStatus.PausedProvider, paused.Status);
        Assert.Equal(6, site.ModelCalls);
        Assert.Equal(0, paused.TokensReserved);
        clock.Time = clock.Time.AddDays(1);
        Assert.Equal(paused.VirtualNow, store.Now(paused));
        site.Mode = "wait";
        await store.Control(run, "resume");
        await controller.Handle(await Claim(run));
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal("completed", session.Status);
        Assert.Equal(9, await db.ModelCalls.CountAsync(c => c.SessionId == session.SessionId));
        Assert.False(await db.DecisionRounds.AnyAsync(r => r.SessionId == session.SessionId));
    }
    [Fact]
    public async Task Budget_blocks_before_first_http_call()
    {
        var run = await store.Create(config with { Settings = config.Settings with { TokenBudget = 100 } });
        await Assert.ThrowsAsync<StopStepException>(async () => await controller.Handle(await Claim(run)));
        await using var db = store.Open();
        Assert.Equal(RunStatus.Paused, (await db.Runs.SingleAsync(r => r.RunId == run)).Status);
        Assert.Equal(0, site.ModelCalls);
    }
    [Fact]
    public async Task Pause_after_views_rebuilds_local_refs_without_duplicate_site_writes()
    {
        site.BreakAfterViews = true;
        var run = await store.Create(config);
        var lease = await Claim(run);
        var failure = await Assert.ThrowsAsync<StopStepException>(() => controller.Handle(lease));
        Assert.Equal(4, site.Views);
        await queue.Interrupt(lease, failure);
        await queue.Recover(run);
        clock.Time += TimeSpan.FromDays(1);
        await store.Control(run, "resume");
        site.BreakAfterViews = false;
        var restarted = new SimulationController(store, new TokenCache(), http);
        await restarted.Handle(await Claim(run));
        Assert.Equal(4, site.Views);
        Assert.Equal(1, site.Puts);
        await using var db = store.Open();
        Assert.Equal(4, await db.Events.CountAsync(e => e.RunId == run && e.EventType == "viewed"));
        Assert.Equal(1, await db.Events.CountAsync(e => e.RunId == run && e.EventType == "reaction_set"));
        Assert.Equal(1, await db.DecisionSessions.CountAsync(s => s.RunId == run && s.Status == "completed"));
    }

    [Theory]
    [InlineData("wrong_account", 0, "disabled")]
    [InlineData("leave", 3, "ready")]
    public async Task Worker_stops_without_polling_inactive_agents(string mode, int calls, string lifecycle)
    {
        site.Mode = mode;
        var run = await store.Create(config);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        await new Worker(store, queue, controller).Run(run, limit.Token);
        await using var db = store.Open();
        Assert.Equal(RunStatus.Completed, (await db.Runs.SingleAsync(r => r.RunId == run)).Status);
        Assert.Equal(lifecycle, (await db.Agents.SingleAsync(a => a.RunId == run)).LifecycleStatus);
        Assert.Equal(calls, site.ModelCalls);
        Assert.DoesNotContain("/api/notifications", site.Operations);
    }

    [Fact]
    public async Task Invalid_model_output_never_opens_site_tools()
    {
        site.Mode = "invalid";
        var run = await store.Create(config);
        await Assert.ThrowsAsync<StopStepException>(async () => await controller.Handle(await Claim(run)));
        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal(6, await db.ModelCalls.CountAsync(c => c.SessionId == session.SessionId && c.Status == "invalid_response"));
        Assert.Equal(["/api/Account/login"], site.Operations);
    }

    [Fact]
    public async Task Delayed_memory_groups_only_compatible_facts_and_keeps_source_journal()
    {
        var run = await store.Create(config);
        await controller.Handle(await Claim(run));
        await using var db = store.Open();
        var agent = await db.Agents.Include(a => a.State).Include(a => a.Run).SingleAsync(a => a.RunId == run);
        var session = await db.DecisionSessions.AsNoTracking().SingleAsync(s => s.RunId == run);
        session.StartedAtVirtual += TimeSpan.FromDays(2);
        var step = new Step(store, new Lease(run, agent.AgentId, session.QueueEventId, "review"),
            Wire.Read<Manifest>(agent.Run!.ManifestJson), agent, session, default);
        var old = await Memory.Context(step, "site-user-1");
        Assert.Contains("archive", old.ToJsonString());
        Assert.Contains("shared hobby", old.ToJsonString());
        Assert.DoesNotContain("card_ref_", old.ToJsonString());
        Assert.DoesNotContain("shared hobby", (await Memory.Context(step, "site-user-2")).ToJsonString());
        Assert.Equal(4, await db.Events.CountAsync(e => e.RunId == run && e.EventType == "impression"));
    }

    [Fact]
    public void Experiment_accepts_only_decision_and_both_motives()
    {
        var roles = new[] { "decision", "approach", "avoidance" }.ToDictionary(k => k, k => new Role("same-model", k));
        var experiment = config with { Roles = roles };
        experiment.Validate();
        roles.Add("extra", new Role("same-model", "extra"));
        Assert.Throws<InvalidDataException>(experiment.Validate);
        roles.Remove("avoidance");
        Assert.Throws<InvalidDataException>(experiment.Validate);
    }

    [Fact]
    public async Task Decision_context_keeps_new_messages_and_separates_old_sentiments_and_contacts()
    {
        var run = await store.Create(config);
        await using var db = store.Open();
        var agent = await db.Agents.SingleAsync(a => a.RunId == run);
        foreach (var key in new[] { "a", "b" })
            db.ContactMemories.Add(new ContactMemory { AgentId = agent.AgentId, ContactKey = key, SiteUserId = key });
        void Add(string key, string sentiment, int ageHours, bool mine = false) =>
            db.AgentMemories.Add(new AgentMemory
            {
                AgentId = agent.AgentId, ContactKey = key, MemoryType = "message_observed",
                CreatedAtVirtual = clock.Time.AddHours(-ageHours), ImportanceScore = 1,
                ContentJson = Wire.Json(new MemoryItem("new detail", "same summary", "plans", sentiment, Mine: mine))
            });
        Add("a", "positive", 48);
        Add("a", "positive", 48);
        Add("a", "negative", 48);
        Add("a", "positive", 48, mine: true);
        Add("b", "positive", 48);
        Add("a", "positive", 0);
        await db.SaveChangesAsync();
        site.Mode = "wait";
        await controller.Handle(await Claim(run));
        var context = System.Text.Json.Nodes.JsonNode.Parse(site.Requests.Last())!["context"]!;
        var memories = context["snapshot"]!["memory"]!["memories"]!.AsArray();
        var fresh = Assert.Single(memories, m => m!["level"]!.ToString() == "detail");
        Assert.Equal("new detail", fresh!["text"]!.ToString());
        var archive = memories.Where(m => m!["level"]!.ToString() == "archive");
        Assert.Equal([1, 1, 1, 2], archive.Select(m => m!["count"]!.GetValue<int>()).Order());
    }

    [Fact]
    public void Changes_saturate_and_unknown_fields_are_rejected()
    {
        var update = new Adjustment("novelty", "increase", 0.5, "test");
        var original = new Weight(0.2, 0, 1);
        var first = Memory.Adjust(original, update, config.Memory, 1);
        var second = Memory.Adjust(first, update, config.Memory, 1);
        Assert.InRange(second.Value, 0.6999, 0.7001);
        Assert.True(second.Value - first.Value < first.Value - original.Value);
        Assert.Throws<System.Text.Json.JsonException>(() => Wire.Read<Choice>("""{"confidence":1,"uncertainty":0,"reason":"test","admin":true}"""));
        Assert.False(Catalog.Valid(new("get_feed_batch", new() { ["limit"] = 6 })));
        Assert.False(Catalog.Valid(new("open_profile", new() { ["card_ref"] = "x", ["id"] = "real-id" })));
    }
}
