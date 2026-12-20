using System.Net;
using MessengerService.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class NotificationOutboxRetryPolicyTests
{
    [Theory]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.BadGateway)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public void RetriesTransientHttpFailures(HttpStatusCode statusCode)
    {
        Assert.True(NotificationOutboxRetryPolicy.ShouldRetry(statusCode));
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.NotFound)]
    [InlineData(HttpStatusCode.UnprocessableEntity)]
    public void DeadLettersTerminalHttpFailures(HttpStatusCode statusCode)
    {
        Assert.False(NotificationOutboxRetryPolicy.ShouldRetry(statusCode));
    }
}
