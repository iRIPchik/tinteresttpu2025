using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Testcontainers.PostgreSql;
using TInterestAPI.Controllers;
using TInterestAPI.Data;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class SimulationEventsControllerIntegrationTests : IAsyncLifetime
{
    private const string ApiKey = "test-only-internal-key";
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await using var db = CreateDb();
        await db.Database.MigrateAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task Ingest_RequiresInternalKeyAndSandboxFlag()
    {
        var request = new SimulationEventBatchRequest { Events = [ErrorEvent(Guid.NewGuid())] };

        var unauthorized = CreateController(ingestionEnabled: true);
        Assert.IsType<UnauthorizedResult>(
            await unauthorized.Ingest(request, CancellationToken.None));

        var disabled = CreateController(ingestionEnabled: false, includeKey: true);
        Assert.IsType<NotFoundResult>(
            await disabled.Ingest(request, CancellationToken.None));
    }

    [Fact]
    public async Task Ingest_IsIdempotentAndRejectsChangedContentForSameId()
    {
        var eventId = Guid.NewGuid();
        var input = ErrorEvent(eventId);

        var first = Assert.IsType<OkObjectResult>(
            await CreateController(ingestionEnabled: true, includeKey: true)
                .Ingest(new SimulationEventBatchRequest { Events = [input] }, CancellationToken.None));
        Assert.Equal(1, ReadCount(first.Value!, "created"));
        Assert.Equal(0, ReadCount(first.Value!, "duplicates"));

        var duplicate = Assert.IsType<OkObjectResult>(
            await CreateController(ingestionEnabled: true, includeKey: true)
                .Ingest(new SimulationEventBatchRequest { Events = [input] }, CancellationToken.None));
        Assert.Equal(0, ReadCount(duplicate.Value!, "created"));
        Assert.Equal(1, ReadCount(duplicate.Value!, "duplicates"));

        var conflict = Assert.IsType<ConflictObjectResult>(
            await CreateController(ingestionEnabled: true, includeKey: true)
                .Ingest(new SimulationEventBatchRequest
                {
                    Events = [ErrorEvent(eventId, errorCode: "different_error")]
                }, CancellationToken.None));
        Assert.NotNull(conflict.Value);
        await using var verificationDb = CreateDb();
        Assert.Equal("test_error", await verificationDb.SimulationEvents
            .Where(e => e.EventId == eventId)
            .Select(e => e.ErrorCode)
            .SingleAsync());
    }

    [Fact]
    public async Task Ingest_RejectsInvalidBatchWithoutSavingItsValidRows()
    {
        var validEventId = Guid.NewGuid();
        var invalid = ErrorEvent(Guid.NewGuid());
        invalid.OccurredAt = DateTimeOffset.Now;
        var response = await CreateController(ingestionEnabled: true, includeKey: true)
            .Ingest(new SimulationEventBatchRequest
            {
                Events = [ErrorEvent(validEventId), invalid]
            }, CancellationToken.None);

        Assert.IsType<BadRequestObjectResult>(response);
        await using var verificationDb = CreateDb();
        Assert.False(await verificationDb.SimulationEvents.AnyAsync(e => e.EventId == validEventId));
    }

    [Fact]
    public async Task Ingest_RequiresCausalImpressionBeforeActionAndAcceptsSyntheticCandidates()
    {
        var candidateId = Guid.NewGuid().ToString();
        await using (var db = CreateDb())
        {
            db.Users.Add(new ApplicationUser
            {
                Id = candidateId,
                UserName = "candidate@sandbox.invalid",
                NormalizedUserName = "CANDIDATE@SANDBOX.INVALID",
                Email = "candidate@sandbox.invalid",
                NormalizedEmail = "CANDIDATE@SANDBOX.INVALID",
                EmailConfirmed = true,
                IsOnboardingCompleted = true,
                FirstName = "Synthetic",
                LastName = "Candidate",
                Nickname = "@synthetic-candidate"
            });
            await db.SaveChangesAsync();
        }

        var impression = ImpressionEvent(candidateId);
        var action = new SimulationEventInput
        {
            EventId = Guid.NewGuid(),
            RunId = impression.RunId,
            SchemaVersion = 1,
            AgentId = impression.AgentId,
            EventType = "profile_view",
            OccurredAt = impression.OccurredAt.AddSeconds(1),
            PolicyVersion = impression.PolicyVersion,
            Synthetic = true,
            CandidateId = candidateId,
            ImpressionEventId = impression.EventId,
            ApiStatus = 200
        };
        var response = Assert.IsType<OkObjectResult>(
            await CreateController(ingestionEnabled: true, includeKey: true)
                .Ingest(new SimulationEventBatchRequest { Events = [impression, action] }, CancellationToken.None));
        Assert.Equal(2, ReadCount(response.Value!, "created"));

        var lateImpression = ImpressionEvent(candidateId);
        var earlyAction = new SimulationEventInput
        {
            EventId = Guid.NewGuid(),
            RunId = lateImpression.RunId,
            SchemaVersion = 1,
            AgentId = lateImpression.AgentId,
            EventType = "profile_view",
            OccurredAt = lateImpression.OccurredAt.AddSeconds(-1),
            PolicyVersion = lateImpression.PolicyVersion,
            Synthetic = true,
            CandidateId = candidateId,
            ImpressionEventId = lateImpression.EventId,
            ApiStatus = 200
        };
        Assert.IsType<BadRequestObjectResult>(
            await CreateController(ingestionEnabled: true, includeKey: true)
                .Ingest(new SimulationEventBatchRequest { Events = [earlyAction, lateImpression] }, CancellationToken.None));
        await using var verificationDb = CreateDb();
        Assert.False(await verificationDb.SimulationEvents.AnyAsync(e => e.EventId == earlyAction.EventId));
    }

    [Fact]
    public async Task SimulationEventMigration_CanBeRolledBackAndReappliedWithDatabaseWrites()
    {
        await using var db = CreateDb();
        var migrations = db.Database.GetMigrations().ToArray();
        Assert.True(migrations.Length >= 2);
        var eventMigration = "20261127110000_AddSimulationEventV2Fields";
        Assert.Contains(eventMigration, migrations);
        var previousMigration = migrations[Array.IndexOf(migrations, eventMigration) - 1];

        await db.Database.MigrateAsync(previousMigration);
        Assert.DoesNotContain(eventMigration, await db.Database.GetAppliedMigrationsAsync());

        await db.Database.MigrateAsync(eventMigration);
        Assert.Contains(eventMigration, await db.Database.GetAppliedMigrationsAsync());
        var eventId = Guid.NewGuid();
        db.SimulationEvents.Add(new SimulationEvent
        {
            EventId = eventId,
            RunId = Guid.NewGuid(),
            AgentId = "migration-test-agent",
            EventType = "impression",
            PolicyVersion = "migration-test-v1",
            CandidateSetId = "migration-test-set",
            Rank = 1,
            Score = 50,
            ClusterRankJson = "{\"qHit\":1}"
        });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var clusterRankJson = await db.SimulationEvents
            .Where(e => e.EventId == eventId)
            .Select(e => e.ClusterRankJson)
            .SingleAsync();
        using var clusterRank = System.Text.Json.JsonDocument.Parse(clusterRankJson!);
        Assert.Equal(1, clusterRank.RootElement.GetProperty("qHit").GetInt32());
        await db.SimulationEvents.Where(e => e.EventId == eventId)
            .ExecuteUpdateAsync(update => update
                .SetProperty(e => e.SchemaVersion, 2)
                .SetProperty(e => e.ConversationId, Guid.NewGuid())
                .SetProperty(e => e.MessageId, Guid.NewGuid())
                .SetProperty(e => e.PromptVersion, "prompt-test-v1"));
        db.ChangeTracker.Clear();
        var v2Fields = await db.SimulationEvents
            .Where(e => e.EventId == eventId)
            .Select(e => new { e.ConversationId, e.MessageId, e.PromptVersion })
            .SingleAsync();
        Assert.NotNull(v2Fields.ConversationId);
        Assert.NotNull(v2Fields.MessageId);
        Assert.Equal("prompt-test-v1", v2Fields.PromptVersion);

        await using var duplicateDb = CreateDb();
        duplicateDb.SimulationEvents.Add(new SimulationEvent
        {
            EventId = eventId,
            RunId = Guid.NewGuid(),
            AgentId = "migration-test-agent",
            EventType = "impression",
            PolicyVersion = "migration-test-v1"
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => duplicateDb.SaveChangesAsync());
    }

    private AppDbContext CreateDb() =>
        new(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options);

    private SimulationEventsController CreateController(bool ingestionEnabled, bool includeKey = false)
    {
        var values = new Dictionary<string, string?>
        {
            ["Sandbox:EventIngestionEnabled"] = ingestionEnabled.ToString(),
            ["InternalAuth:ApiKey"] = ApiKey
        };
        var controller = new SimulationEventsController(
            CreateDb(),
            new ConfigurationBuilder().AddInMemoryCollection(values).Build());
        var context = new DefaultHttpContext();
        if (includeKey)
            context.Request.Headers["X-Internal-Api-Key"] = ApiKey;
        controller.ControllerContext = new ControllerContext { HttpContext = context };
        return controller;
    }

    private static SimulationEventInput ErrorEvent(Guid eventId, string errorCode = "test_error") => new()
    {
        EventId = eventId,
        RunId = Guid.NewGuid(),
        SchemaVersion = 1,
        AgentId = "agent-integration-test",
        EventType = "error",
        OccurredAt = DateTimeOffset.UtcNow,
        PolicyVersion = "integration-test-v1",
        Synthetic = true,
        Operation = "test",
        ErrorCode = errorCode,
        Retryable = false
    };

    private static SimulationEventInput ImpressionEvent(string candidateId) => new()
    {
        EventId = Guid.NewGuid(),
        RunId = Guid.NewGuid(),
        SchemaVersion = 1,
        AgentId = "agent-integration-test",
        EventType = "impression",
        OccurredAt = DateTimeOffset.UtcNow,
        PolicyVersion = "integration-test-v1",
        Synthetic = true,
        CandidateId = candidateId,
        Source = "matching_batch",
        CandidateSetId = Guid.NewGuid().ToString("N"),
        Rank = 1,
        Score = 42.0
    };

    private static int ReadCount(object response, string propertyName) =>
        (int)response.GetType().GetProperty(propertyName)!.GetValue(response)!;
}
