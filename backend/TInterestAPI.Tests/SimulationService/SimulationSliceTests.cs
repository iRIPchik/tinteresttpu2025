using Microsoft.EntityFrameworkCore;
using System.Net;
using System.Text.Json.Nodes;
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

    // These scenarios exercise pause/resume, independently of the live provider retry policy.
    async Task<Guid> CreateRunWithFiveRetries()
    {
        var id = await store.Create(config);
        await using var db = store.Open();
        var run = await db.Runs.SingleAsync(r => r.RunId == id);
        var manifest = Wire.Read<Manifest>(run.ManifestJson);
        run.ManifestJson = Wire.Json(manifest with { RetryCount = 5 });
        await db.SaveChangesAsync();
        return id;
    }

    [Fact]
    public async Task Interactive_queue_payload_wins_over_overdue_routine_work()
    {
        var second = config.Agents[0] with
        {
            SiteUserId = "operator-target",
            SecretRef = config.Settings.KeyRef + "_SECOND"
        };
        Environment.SetEnvironmentVariable(second.SecretRef, """{"email":"second@example.invalid","password":"mock"}""");
        try
        {
            var run = await store.Create(config with { Agents = [config.Agents[0], second] });
            await using var db = store.Open();
            var target = await db.Agents.SingleAsync(a => a.SiteUserId == second.SiteUserId);
            var routine = await db.QueueEvents.SingleAsync(q => q.AgentId == target.AgentId && q.EventType == "agent_wake");
            routine.PayloadJson = """{"priority":"interactive","origin":"human_operator"}""";
            routine.ScheduledAt = routine.VirtualAt = clock.Time.AddMinutes(-5);
            await db.SaveChangesAsync();

            var lease = await queue.Claim(run, 1);
            Assert.NotNull(lease);
            Assert.Equal(target.AgentId, lease!.AgentId);
        }
        finally
        {
            Environment.SetEnvironmentVariable(second.SecretRef, null);
        }
    }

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
        var run = await CreateRunWithFiveRetries();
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
    public async Task Local_time_in_every_role_matches_the_utc_instant_even_across_midnight()
    {
        clock.Time = new DateTimeOffset(2026, 12, 14, 22, 10, 0, TimeSpan.Zero);
        site.Mode = "wait";
        var run = await store.Create(config with { Settings = config.Settings with { UtcOffsetMinutes = 420 } });
        await controller.Handle(await Claim(run));
        Assert.NotEmpty(site.Requests);
        foreach (var request in site.Requests)
        {
            var time = JsonNode.Parse(request)!["context"]!["snapshot"]!["virtual_time"]!.GetValue<DateTimeOffset>();
            Assert.Equal(clock.Time, time);
            Assert.Equal(TimeSpan.FromHours(7), time.Offset);
            Assert.Equal(15, time.Day);
            Assert.Equal(5, time.Hour);
        }
        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal(clock.Time.AddSeconds(600), session.NextCheckAtVirtual);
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
    public async Task Low_confidence_starts_direct_debate_and_the_last_message_resolves_action()
    {
        site.Mode = "wait";
        site.ModelAnswer = choice =>
        {
            var input = JsonNode.Parse(site.Requests.Last())!;
            var stage = input["stage"]!.ToString();
            return stage switch
            {
                "motive" => choice with
                {
                    Confidence = 0.4,
                    Uncertainty = 0.6,
                    Proposal = "Нужно проверить, есть ли смысл продолжать."
                },
                "debate" => choice with
                {
                    Position = "agree",
                    Consensus = "reached",
                    FinalAction = "wait",
                    Behavior = "idle",
                    NextSeconds = 600,
                    Reason = "Обе стороны согласились сделать короткую паузу."
                },
                _ => choice
            };
        };
        var run = await store.Create(config);

        await controller.Handle(await Claim(run));

        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.True(session.DebateRequired);
        Assert.Equal(1, await db.DecisionRounds.CountAsync(r => r.SessionId == session.SessionId));
        Assert.Contains(await db.ModelCalls
            .Where(c => c.SessionId == session.SessionId && c.RoleName == "approach")
            .Select(c => c.Step)
            .ToArrayAsync(), step => step > 0);
        Assert.Contains(await db.ModelCalls
            .Where(c => c.SessionId == session.SessionId && c.RoleName == "avoidance")
            .Select(c => c.Step)
            .ToArrayAsync(), step => step > 0);
        Assert.Contains(site.Requests, request =>
            JsonNode.Parse(request)!["stage"]!.ToString() == "debate" &&
            JsonNode.Parse(request)!["context"]!["debate_messages"]!.AsArray().Count >= 2);
    }

    [Fact]
    public async Task Observation_result_returns_to_the_motive_that_requested_cards()
    {
        site.Mode = "feed";
        var firstMotive = true;
        site.ModelAnswer = choice =>
        {
            var input = JsonNode.Parse(site.Requests.Last())!;
            var stage = input["stage"]!.ToString();
            if (stage == "motive" && firstMotive)
            {
                firstMotive = false;
                return choice with
                {
                    Observation = new("get_feed_batch", new() { ["limit"] = 2 }),
                    Proposal = "Проверю несколько карточек, чтобы понять, есть ли смысл продолжать."
                };
            }
            return stage == "choose" ? choice with
            {
                Observation = null,
                FinalAction = "wait",
                Behavior = "idle",
                NextSeconds = 600,
                Reason = "Данных достаточно для короткой паузы."
            } : choice;
        };
        var run = await store.Create(config);

        await controller.Handle(await Claim(run));

        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        var assess = (await db.ModelCalls.Where(c => c.SessionId == session.SessionId).ToArrayAsync())
            .Single(c => Wire.Read<ModelCallRequest>(c.RequestJson).Stage == "assess");
        Assert.Equal("approach", assess.RoleName);
        var request = Wire.Read<ModelCallRequest>(assess.RequestJson);
        Assert.Contains(request.Context["untrusted_content"]!.AsArray(),
            item => item?["data"]?["cards"] is JsonArray cards && cards.Count == 2);
        Assert.Equal(2, site.Views);
        Assert.DoesNotContain((await db.ModelCalls.Where(c => c.SessionId == session.SessionId).ToArrayAsync())
            .Where(c => Wire.Read<ModelCallRequest>(c.RequestJson).Stage == "assess")
            .Select(c => c.RoleName), role => role == "decision");
    }

    [Fact]
    public async Task Unknown_motive_metadata_is_dropped_before_state_commit()
    {
        site.Mode = "wait";
        var firstMotive = true;
        site.ModelAnswer = choice =>
        {
            var input = JsonNode.Parse(site.Requests.Last())!;
            var stage = input["stage"]!.ToString();
            if (stage == "motive" && firstMotive)
            {
                firstMotive = false;
                return choice with
                {
                    Proposal = "Оставлю решение за медиатором после проверки контекста.",
                    ParameterReview =
                    [
                        new("session.initiative", "increase", 1, "неизвестный параметр"),
                        new("contact.trust", "increase", 1, "нет текущей ссылки", "old-user-id")
                    ]
                };
            }
            return choice;
        };
        var run = await store.Create(config);

        await controller.Handle(await Claim(run));

        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal("completed", session.Status);
        Assert.DoesNotContain(await db.QueueEvents.Where(q => q.AgentId == session.AgentId)
            .Select(q => q.LastErrorJson).ToArrayAsync(), error => error?.Contains("Exception") == true);
        var state = await db.AgentStates.SingleAsync(s => s.AgentId == session.AgentId);
        Assert.DoesNotContain("session.initiative", state.CoefficientsJson);
    }

    [Fact]
    public async Task Pause_after_views_rebuilds_local_refs_without_duplicate_site_writes()
    {
        site.BreakAfterViews = true;
        var run = await CreateRunWithFiveRetries();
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
        var lease = await Claim(run);
        var error = await Assert.ThrowsAsync<ModelOutputException>(() => controller.Handle(lease));
        await queue.Interrupt(lease, error);
        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        Assert.Equal(6, await db.ModelCalls.CountAsync(c => c.SessionId == session.SessionId && c.Status == "invalid_response"));
        Assert.Contains("reason:", error.ValidationError);
        Assert.Equal(error.ValidationError, JsonNode.Parse(site.Requests[1])!["validation_error"]!.ToString());
        Assert.Equal(RunStatus.Running, (await db.Runs.SingleAsync(r => r.RunId == run)).Status);
        Assert.Null(await queue.Claim(run, 10));
        Assert.Equal(["/api/Account/login"], site.Operations);
    }

    [Fact]
    public async Task Correction_is_logged_billed_and_not_counted_as_a_provider_failure()
    {
        site.Mode = "wait";
        site.ProviderReplies = new([HttpStatusCode.TooManyRequests, HttpStatusCode.OK,
            .. Enumerable.Repeat(HttpStatusCode.ServiceUnavailable, 5)]);
        site.ModelAnswer = choice => site.ModelCalls == 2 ? choice with { Confidence = 2 } : choice;
        var run = await store.Create(config);
        await controller.Handle(await Claim(run));
        await using var db = store.Open();
        var session = await db.DecisionSessions.SingleAsync(s => s.RunId == run);
        var calls = await db.ModelCalls.Where(c => c.SessionId == session.SessionId && c.Step == 1)
            .OrderBy(c => c.AttemptNo).ToArrayAsync();
        Assert.Equal(8, calls.Length);
        Assert.Equal("rate_limited", calls[0].Status);
        Assert.Equal("invalid_response", calls[1].Status);
        var error = JsonNode.Parse(calls[1].ErrorJson!)!["validation_error"]!.ToString();
        Assert.Contains("confidence:", error);
        Assert.Equal(error, Wire.Read<ModelCallRequest>(calls[^1].RequestJson).ValidationError);
        Assert.Equal(error, JsonNode.Parse(site.Requests[1])!["validation_error"]!.ToString());
        Assert.True(calls[^1].ReservedTokens > calls[1].ReservedTokens);
        Assert.Null(JsonNode.Parse(site.Requests[2])!["validation_error"]);
        Assert.Equal("completed", session.Status);
        var row = await db.Runs.SingleAsync(r => r.RunId == run);
        Assert.Equal(RunStatus.Running, row.Status);
        Assert.Equal(120, row.TokensUsed);
        Assert.Equal(0, row.TokensReserved);
    }

    [Fact]
    public async Task Rejected_choice_defers_one_agent_and_replays_without_duplicate_views()
    {
        var second = config.Agents[0] with { SiteUserId = "other-id", SecretRef = config.Settings.KeyRef + "_SECOND", StartAfterSeconds = 1 };
        Environment.SetEnvironmentVariable(second.SecretRef, """{"email":"second@example.invalid","password":"mock"}""");
        try
        {
            var run = await store.Create(config with { Agents = [config.Agents[0], second], Settings = config.Settings with { PollSeconds = 300 } });
            var lease = await Claim(run);
            site.ModelAnswer = c => c.FinalAction != null ? c with { NextSeconds = -1 } : c;
            var error = await Assert.ThrowsAsync<ModelOutputException>(() => controller.Handle(lease));
            await queue.Interrupt(lease, error);
            Assert.Equal(4, site.Views);
            Assert.Equal(0, site.Puts);
            await using var db = store.Open();
            var task = await db.QueueEvents.AsNoTracking().SingleAsync(q => q.QueueEventId == lease.TaskId);
            Assert.Equal(QueueEventStatus.RetryScheduled, task.Status);
            Assert.Equal(clock.Time.AddMinutes(1), task.ScheduledAt);
            Assert.Null(task.ClaimedBy);
            clock.Time = clock.Time.AddSeconds(1);
            var other = await Claim(run);
            Assert.NotEqual(lease.AgentId, other.AgentId);
            site.Mode = "wait";
            site.LoginId = second.SiteUserId;
            site.ModelAnswer = c => c;
            await controller.Handle(other);
            Assert.Null(await queue.Claim(run, 10));
            clock.Time = task.ScheduledAt;
            site.Mode = "feed";
            var retry = await Claim(run);
            Assert.Equal(lease.TaskId, retry.TaskId);
            await controller.Handle(retry);
            Assert.Equal(4, site.Views);
            Assert.Equal(1, site.Puts);
            Assert.Contains("next_seconds:", JsonNode.Parse(site.Requests.Last())!["validation_error"]!.ToString());
            Assert.Equal(2, await db.DecisionSessions.CountAsync(s => s.RunId == run && s.Status == "completed"));
            Assert.False(await db.Events.AnyAsync(e => e.RunId == run && e.EventType == "provider_failed"));
        }
        finally { Environment.SetEnvironmentVariable(second.SecretRef, null); }
    }

    [Fact]
    public async Task Persistent_invalid_output_is_bounded_without_freezing_run()
    {
        site.Mode = "invalid";
        var run = await store.Create(config with { Settings = config.Settings with { PollSeconds = 600 } });
        for (var batch = 1; batch <= 3; batch++)
        {
            var lease = await Claim(run);
            var error = await Assert.ThrowsAsync<ModelOutputException>(() => controller.Handle(lease));
            await queue.Interrupt(lease, error);
            clock.Time = clock.Time.AddMinutes(batch);
        }
        await using var db = store.Open();
        Assert.Null(await queue.Claim(run, 10));
        Assert.Equal(2, await db.Events.CountAsync(e => e.RunId == run && e.EventType == "model_step_deferred"));
        Assert.Equal(1, await db.Events.CountAsync(e => e.RunId == run && e.EventType == "step_failed"));
        var row = await db.Runs.SingleAsync(r => r.RunId == run);
        Assert.Equal(RunStatus.Running, row.Status);
        Assert.Equal(0, row.TokensReserved);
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
