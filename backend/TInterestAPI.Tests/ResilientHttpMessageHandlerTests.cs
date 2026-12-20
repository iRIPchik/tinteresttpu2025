using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using MessengerResilienceHandler = MessengerService.Services.ResilientHttpMessageHandler;
using ApiResilienceHandler = TInterestAPI.Services.ResilientHttpMessageHandler;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class ResilientHttpMessageHandlerTests
{
    [Fact]
    public async Task Get_RetriesTransientFailureAndReturnsSuccessfulResponse()
    {
        var inner = new SequenceHandler(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            new HttpResponseMessage(HttpStatusCode.OK));
        using var handler = CreateApiHandler(inner);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://downstream.test/resource");

        using var response = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, inner.CallCount);
    }

    [Fact]
    public async Task Post_DoesNotRetryTransientFailureWithoutIdempotencyContract()
    {
        var inner = new SequenceHandler(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var handler = CreateApiHandler(inner);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://downstream.test/resource")
        {
            Content = new StringContent("{}")
        };

        using var response = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(1, inner.CallCount);
    }

    [Fact]
    public async Task IdempotentJsonPost_RetriesTransientFailure()
    {
        var inner = new SequenceHandler(
            new HttpResponseMessage(HttpStatusCode.ServiceUnavailable),
            new HttpResponseMessage(HttpStatusCode.OK));
        using var handler = CreateApiHandler(inner);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://downstream.test/resource")
        {
            Content = new StringContent("{}")
        };
        request.Headers.Add("Idempotency-Key", "source-1");

        using var response = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, inner.CallCount);
    }

    [Fact]
    public async Task CircuitBreaker_RejectsCallsAfterConfiguredFailureThreshold()
    {
        var inner = new SequenceHandler(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        using var handler = CreateApiHandler(inner, circuitThreshold: 1, maxRetries: 0);
        using var invoker = new HttpMessageInvoker(handler);
        using var firstRequest = new HttpRequestMessage(HttpMethod.Get, "https://downstream.test/first");
        using var firstResponse = await invoker.SendAsync(firstRequest, CancellationToken.None);
        using var secondRequest = new HttpRequestMessage(HttpMethod.Get, "https://downstream.test/second");

        await Assert.ThrowsAsync<HttpRequestException>(
            () => invoker.SendAsync(secondRequest, CancellationToken.None));
        Assert.Equal(HttpStatusCode.ServiceUnavailable, firstResponse.StatusCode);
        Assert.Equal(1, inner.CallCount);
    }

    [Fact]
    public async Task MessengerHandler_AlsoRetriesIdempotentReads()
    {
        var inner = new SequenceHandler(
            new HttpResponseMessage(HttpStatusCode.BadGateway),
            new HttpResponseMessage(HttpStatusCode.OK));
        using var handler = CreateMessengerHandler(inner);
        using var invoker = new HttpMessageInvoker(handler);
        using var request = new HttpRequestMessage(HttpMethod.Get, "https://downstream.test/resource");

        using var response = await invoker.SendAsync(request, CancellationToken.None);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, inner.CallCount);
    }

    private static ApiResilienceHandler CreateApiHandler(
        HttpMessageHandler inner,
        int circuitThreshold = 5,
        int maxRetries = 2)
    {
        var handler = new ApiResilienceHandler(
            CreateConfiguration(circuitThreshold, maxRetries),
            NullLogger<ApiResilienceHandler>.Instance)
        {
            InnerHandler = inner
        };
        return handler;
    }

    private static MessengerResilienceHandler CreateMessengerHandler(
        HttpMessageHandler inner,
        int circuitThreshold = 5,
        int maxRetries = 2)
        => new(
            CreateConfiguration(circuitThreshold, maxRetries),
            NullLogger<MessengerResilienceHandler>.Instance)
        {
            InnerHandler = inner
        };

    private static IConfiguration CreateConfiguration(int circuitThreshold, int maxRetries)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["HttpResilience:MaxRetries"] = maxRetries.ToString(),
                ["HttpResilience:BaseDelayMilliseconds"] = "10",
                ["HttpResilience:CircuitFailureThreshold"] = circuitThreshold.ToString(),
                ["HttpResilience:CircuitBreakSeconds"] = "30"
            })
            .Build();

    private sealed class SequenceHandler(params HttpResponseMessage[] responses) : HttpMessageHandler
    {
        private int _callCount;
        public int CallCount => _callCount;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            var index = Interlocked.Increment(ref _callCount) - 1;
            return Task.FromResult(responses[Math.Min(index, responses.Length - 1)]);
        }
    }
}
