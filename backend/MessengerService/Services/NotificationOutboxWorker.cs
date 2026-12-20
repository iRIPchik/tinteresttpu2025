using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MessengerService.Data;
using MessengerService.Models;

namespace MessengerService.Services;

public sealed class NotificationOutboxWorker : BackgroundService
{
    private const int BatchSize = 20;
    private const int MaxAttempts = 10;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LeaseDuration = TimeSpan.FromMinutes(2);
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<NotificationOutboxWorker> _logger;

    public NotificationOutboxWorker(
        IServiceScopeFactory scopeFactory,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<NotificationOutboxWorker> logger)
    {
        _scopeFactory = scopeFactory;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var processed = await ProcessBatchOnceAsync(stoppingToken);
                if (processed == 0)
                    await Task.Delay(PollInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Notification outbox worker iteration failed.");
                await Task.Delay(PollInterval, stoppingToken);
            }
        }
    }

    public async Task<int> ProcessBatchOnceAsync(CancellationToken cancellationToken)
    {
        using var scope = _scopeFactory.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MessengerDbContext>();
        var now = DateTime.UtcNow;
        var candidates = await db.OutboxMessages
            .Where(e => !e.IsDeadLetter &&
                        e.ProcessedAt == null &&
                        e.AvailableAt <= now &&
                        (e.LockedUntil == null || e.LockedUntil < now))
            .OrderBy(e => e.AvailableAt)
            .ThenBy(e => e.OccurredAt)
            .Take(BatchSize)
            .ToListAsync(cancellationToken);

        var pendingSummary = await db.OutboxMessages
            .Where(e => !e.IsDeadLetter && e.ProcessedAt == null)
            .GroupBy(_ => 1)
            .Select(group => new
            {
                Count = group.Count(),
                Oldest = group.Min(e => (DateTime?)e.OccurredAt)
            })
            .SingleOrDefaultAsync(cancellationToken);
        var deadLetterCount = await db.OutboxMessages.CountAsync(e => e.IsDeadLetter, cancellationToken);
        MessengerMetrics.OutboxPending.Set(pendingSummary?.Count ?? 0);
        MessengerMetrics.OutboxOldestPendingAge.Set(
            pendingSummary?.Oldest is { } oldest
                ? Math.Max(0, (now - oldest).TotalSeconds)
                : 0);
        MessengerMetrics.OutboxDeadLetter.Set(deadLetterCount);

        var processed = 0;
        foreach (var candidate in candidates)
        {
            var claimed = await db.OutboxMessages
                .Where(e => e.Id == candidate.Id &&
                            e.ProcessedAt == null &&
                            (e.LockedUntil == null || e.LockedUntil < now))
                .ExecuteUpdateAsync(update => update
                    .SetProperty(e => e.LockedUntil, now.Add(LeaseDuration))
                    .SetProperty(e => e.Attempts, e => e.Attempts + 1), cancellationToken);

            if (claimed == 0)
                continue;

            processed++;
            await DeliverAsync(db, candidate, cancellationToken);
        }

        return processed;
    }

    private async Task DeliverAsync(
        MessengerDbContext db,
        OutboxMessage eventMessage,
        CancellationToken cancellationToken)
    {
        try
        {
            var apiKey = _configuration["NotificationService:InternalApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
                throw new InvalidOperationException("NotificationService:InternalApiKey is not configured.");

            var payload = JsonSerializer.Deserialize<NotificationOutboxPayload>(eventMessage.PayloadJson)
                ?? throw new InvalidOperationException("Outbox payload is invalid.");
            var client = _httpClientFactory.CreateClient("NotificationService");
            using var request = new HttpRequestMessage(HttpMethod.Post, "/api/notifications/internal")
            {
                Content = JsonContent.Create(new
                {
                    userId = payload.UserId,
                    type = payload.Type,
                    payloadJson = payload.PayloadJson,
                    idempotencyKey = eventMessage.IdempotencyKey
                })
            };
            request.Headers.Add("X-Internal-Api-Key", apiKey);
            request.Headers.Add("Idempotency-Key", eventMessage.IdempotencyKey);

            using var response = await client.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"NotificationService returned {(int)response.StatusCode}.",
                    inner: null,
                    statusCode: response.StatusCode);

            await db.OutboxMessages
                .Where(e => e.Id == eventMessage.Id)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(e => e.ProcessedAt, DateTime.UtcNow)
                    .SetProperty(e => e.LockedUntil, (DateTime?)null)
                    .SetProperty(e => e.LastError, (string?)null), cancellationToken);
            MessengerMetrics.OutboxDeliveryAttempts.WithLabels("success").Inc();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            var nextAttempt = eventMessage.Attempts + 1;
            var retryable = IsRetryableFailure(ex);
            var deadLetter = !retryable || nextAttempt >= MaxAttempts;
            var nextAvailableAt = deadLetter
                ? DateTime.MaxValue
                : DateTime.UtcNow.AddSeconds(Math.Min(300, Math.Pow(2, Math.Min(nextAttempt, 8))));

            await db.OutboxMessages
                .Where(e => e.Id == eventMessage.Id)
                .ExecuteUpdateAsync(update => update
                    .SetProperty(e => e.AvailableAt, nextAvailableAt)
                    .SetProperty(e => e.LockedUntil, (DateTime?)null)
                    .SetProperty(e => e.IsDeadLetter, deadLetter)
                    .SetProperty(e => e.LastError, ex.Message), cancellationToken);
            MessengerMetrics.OutboxDeliveryAttempts.WithLabels(deadLetter ? "dead_letter" : "retry").Inc();

            _logger.LogWarning(ex,
                "Notification outbox event {EventId} delivery failed. Attempt={Attempt}, DeadLetter={DeadLetter}",
                eventMessage.Id,
                nextAttempt,
                deadLetter);
        }
    }

    private static bool IsRetryableFailure(Exception exception)
        => exception switch
        {
            HttpRequestException { StatusCode: { } statusCode } =>
                NotificationOutboxRetryPolicy.ShouldRetry(statusCode),
            HttpRequestException => true,
            TaskCanceledException => true,
            JsonException => false,
            InvalidOperationException => false,
            _ => true
        };

    private sealed record NotificationOutboxPayload(
        string UserId,
        string Type,
        string? PayloadJson);
}
