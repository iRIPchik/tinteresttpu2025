using System.Net;

namespace TInterestAPI.Services;

public sealed class ResilientHttpMessageHandler : DelegatingHandler
{
    private readonly IConfiguration _configuration;
    private readonly ILogger<ResilientHttpMessageHandler> _logger;
    private readonly object _gate = new();
    private int _consecutiveFailures;
    private DateTime _circuitOpenedUntilUtc;

    public ResilientHttpMessageHandler(
        IConfiguration configuration,
        ILogger<ResilientHttpMessageHandler> logger)
    {
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken)
    {
        var retryableRequest = IsRetryableRequest(request);
        var maxRetries = Math.Clamp(
            _configuration.GetValue("HttpResilience:MaxRetries", 2),
            0,
            5);
        var baseDelayMs = Math.Clamp(
            _configuration.GetValue("HttpResilience:BaseDelayMilliseconds", 200),
            10,
            10_000);

        for (var attempt = 0; ; attempt++)
        {
            EnsureCircuitClosed();
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                if (!IsTransientStatus(response.StatusCode))
                {
                    RecordSuccess();
                    return response;
                }

                RecordFailure(response.StatusCode);
                if (!retryableRequest || attempt >= maxRetries)
                    return response;

                response.Dispose();
                await DelayBeforeRetryAsync(attempt, baseDelayMs, cancellationToken);
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                RecordFailure(null);
                if (!retryableRequest || attempt >= maxRetries)
                    throw;

                await DelayBeforeRetryAsync(attempt, baseDelayMs, cancellationToken);
            }
            catch (HttpRequestException ex)
            {
                RecordFailure(ex.StatusCode);
                if (!retryableRequest || attempt >= maxRetries)
                    throw;

                await DelayBeforeRetryAsync(attempt, baseDelayMs, cancellationToken);
            }
        }
    }

    private static bool IsRetryableRequest(HttpRequestMessage request)
    {
        if (request.Method == HttpMethod.Get ||
            request.Method == HttpMethod.Head ||
            request.Method == HttpMethod.Options ||
            request.Method == HttpMethod.Delete)
        {
            return true;
        }

        return request.Method == HttpMethod.Post &&
               request.Headers.Contains("Idempotency-Key") &&
               request.Content is System.Net.Http.Json.JsonContent or StringContent;
    }

    private static bool IsTransientStatus(HttpStatusCode statusCode)
        => statusCode == HttpStatusCode.RequestTimeout ||
           statusCode == HttpStatusCode.TooManyRequests ||
           (int)statusCode >= 500;

    private async Task DelayBeforeRetryAsync(
        int attempt,
        int baseDelayMs,
        CancellationToken cancellationToken)
    {
        var delay = TimeSpan.FromMilliseconds(
            Math.Min(10_000, baseDelayMs * Math.Pow(2, attempt)));
        _logger.LogDebug(
            "Retrying outbound HTTP request after {DelayMilliseconds} ms.",
            delay.TotalMilliseconds);
        await Task.Delay(delay, cancellationToken);
    }

    private void EnsureCircuitClosed()
    {
        lock (_gate)
        {
            if (_circuitOpenedUntilUtc > DateTime.UtcNow)
                throw new HttpRequestException("Outbound HTTP circuit is open.");
        }
    }

    private void RecordSuccess()
    {
        lock (_gate)
        {
            _consecutiveFailures = 0;
            _circuitOpenedUntilUtc = DateTime.MinValue;
        }
    }

    private void RecordFailure(HttpStatusCode? statusCode)
    {
        lock (_gate)
        {
            _consecutiveFailures++;
            var threshold = Math.Clamp(
                _configuration.GetValue("HttpResilience:CircuitFailureThreshold", 5),
                1,
                100);
            if (_consecutiveFailures >= threshold)
            {
                var breakSeconds = Math.Clamp(
                    _configuration.GetValue("HttpResilience:CircuitBreakSeconds", 30),
                    1,
                    600);
                _circuitOpenedUntilUtc = DateTime.UtcNow.AddSeconds(breakSeconds);
                _logger.LogWarning(
                    "Outbound HTTP circuit opened after {FailureCount} consecutive failures. Status={StatusCode}",
                    _consecutiveFailures,
                    statusCode);
            }
        }
    }
}
