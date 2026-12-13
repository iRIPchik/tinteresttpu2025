using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MessengerService.Data;
using MessengerService.Models;
using MessengerService.Services;
using Testcontainers.PostgreSql;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class NotificationOutboxWorkerIntegrationTests : IAsyncLifetime
{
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
    public async Task Worker_ProcessesEventExactlyOnce_WhenRunRepeatedly()
    {
        var idempotencyKey = $"message:{Guid.NewGuid():N}:user-2";
        await SeedAsync(new OutboxMessage
        {
            EventType = "notification.message_received",
            IdempotencyKey = idempotencyKey,
            PayloadJson = """{"UserId":"user-2","Type":"message_received","PayloadJson":"{}"}"""
        });

        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        await using var provider = BuildProvider(handler);
        var worker = CreateWorker(provider);

        Assert.Equal(1, await worker.ProcessBatchOnceAsync(CancellationToken.None));
        Assert.Equal(0, await worker.ProcessBatchOnceAsync(CancellationToken.None));

        await using var verifyDb = CreateDb();
        var eventRow = await verifyDb.OutboxMessages.SingleAsync();
        Assert.NotNull(eventRow.ProcessedAt);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task Worker_RetriesAndKeepsEventPending_WhenDownstreamUnavailable()
    {
        await SeedAsync(new OutboxMessage
        {
            EventType = "notification.message_received",
            IdempotencyKey = $"message:{Guid.NewGuid():N}:user-2",
            PayloadJson = """{"UserId":"user-2","Type":"message_received","PayloadJson":"{}"}"""
        });

        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        await using var provider = BuildProvider(handler);
        var worker = CreateWorker(provider);

        Assert.Equal(1, await worker.ProcessBatchOnceAsync(CancellationToken.None));

        await using var verifyDb = CreateDb();
        var eventRow = await verifyDb.OutboxMessages.SingleAsync();
        Assert.Null(eventRow.ProcessedAt);
        Assert.False(eventRow.IsDeadLetter);
        Assert.Equal(1, eventRow.Attempts);
        Assert.True(eventRow.AvailableAt > DateTime.UtcNow);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task Worker_ReclaimsExpiredLease()
    {
        await SeedAsync(new OutboxMessage
        {
            EventType = "notification.message_received",
            IdempotencyKey = $"message:{Guid.NewGuid():N}:user-2",
            PayloadJson = """{"UserId":"user-2","Type":"message_received","PayloadJson":"{}"}""",
            LockedUntil = DateTime.UtcNow.AddMinutes(-1),
            Attempts = 1
        });

        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        await using var provider = BuildProvider(handler);
        var worker = CreateWorker(provider);

        Assert.Equal(1, await worker.ProcessBatchOnceAsync(CancellationToken.None));

        await using var verifyDb = CreateDb();
        Assert.NotNull((await verifyDb.OutboxMessages.SingleAsync()).ProcessedAt);
        Assert.Equal(1, handler.CallCount);
    }

    [Fact]
    public async Task Worker_TreatsConsumerCancellationAsRetryableFailure()
    {
        await SeedAsync(new OutboxMessage
        {
            EventType = "notification.message_received",
            IdempotencyKey = $"message:{Guid.NewGuid():N}:user-2",
            PayloadJson = """{"UserId":"user-2","Type":"message_received","PayloadJson":"{}"}"""
        });

        var handler = new RecordingHandler(_ => throw new TaskCanceledException("downstream timeout"));
        await using var provider = BuildProvider(handler);
        var worker = CreateWorker(provider);

        Assert.Equal(1, await worker.ProcessBatchOnceAsync(CancellationToken.None));

        await using var verifyDb = CreateDb();
        var eventRow = await verifyDb.OutboxMessages.SingleAsync();
        Assert.Null(eventRow.ProcessedAt);
        Assert.False(eventRow.IsDeadLetter);
        Assert.Equal(1, eventRow.Attempts);
    }

    [Fact]
    public async Task Worker_LeavesLeaseForRecoveryWhenConsumerIsCanceled()
    {
        await SeedAsync(new OutboxMessage
        {
            EventType = "notification.message_received",
            IdempotencyKey = $"message:{Guid.NewGuid():N}:user-2",
            PayloadJson = """{"UserId":"user-2","Type":"message_received","PayloadJson":"{}"}"""
        });

        using var cancellation = new CancellationTokenSource();
        var crashHandler = new CancelOnSendHandler(cancellation);
        await using var crashingProvider = BuildProvider(crashHandler);
        var crashingWorker = CreateWorker(crashingProvider);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => crashingWorker.ProcessBatchOnceAsync(cancellation.Token));

        await using (var verifyLeaseDb = CreateDb())
        {
            var leasedEvent = await verifyLeaseDb.OutboxMessages.SingleAsync();
            Assert.Null(leasedEvent.ProcessedAt);
            Assert.Equal(1, leasedEvent.Attempts);
            Assert.True(leasedEvent.LockedUntil > DateTime.UtcNow);

            leasedEvent.LockedUntil = DateTime.UtcNow.AddSeconds(-1);
            await verifyLeaseDb.SaveChangesAsync();
        }

        var recoveryHandler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        await using var recoveryProvider = BuildProvider(recoveryHandler);
        var recoveryWorker = CreateWorker(recoveryProvider);
        Assert.Equal(1, await recoveryWorker.ProcessBatchOnceAsync(CancellationToken.None));

        await using var finalDb = CreateDb();
        Assert.NotNull((await finalDb.OutboxMessages.SingleAsync()).ProcessedAt);
        Assert.Equal(1, recoveryHandler.CallCount);
    }

    private async Task SeedAsync(OutboxMessage message)
    {
        await using var db = CreateDb();
        db.OutboxMessages.Add(message);
        await db.SaveChangesAsync();
    }

    private MessengerDbContext CreateDb()
        => new(new DbContextOptionsBuilder<MessengerDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options);

    private ServiceProvider BuildProvider(HttpMessageHandler handler)
    {
        var services = new ServiceCollection();
        services.AddDbContext<MessengerDbContext>(options =>
            options.UseNpgsql(_postgres.GetConnectionString()));
        services.AddHttpClient("NotificationService")
            .ConfigureHttpClient(client => client.BaseAddress = new Uri("http://notification.test"))
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        return services.BuildServiceProvider();
    }

    private NotificationOutboxWorker CreateWorker(ServiceProvider provider)
        => new(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<IHttpClientFactory>(),
            new ConfigurationBuilder()
                .AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["NotificationService:InternalApiKey"] = "test-key"
                })
                .Build(),
            NullLogger<NotificationOutboxWorker>.Instance);

    private sealed class RecordingHandler(
        Func<HttpRequestMessage, HttpResponseMessage> responseFactory) : HttpMessageHandler
    {
        private int _callCount;

        public int CallCount => _callCount;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref _callCount);
            return Task.FromResult(responseFactory(request));
        }
    }

    private sealed class CancelOnSendHandler(CancellationTokenSource cancellation) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            cancellation.Cancel();
            cancellationToken.ThrowIfCancellationRequested();
            throw new InvalidOperationException("Cancellation token was not propagated.");
        }
    }
}
