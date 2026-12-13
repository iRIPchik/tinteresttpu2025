using System.Net;

namespace MessengerService.Services;

public static class NotificationOutboxRetryPolicy
{
    public static bool ShouldRetry(HttpStatusCode statusCode)
        => statusCode is HttpStatusCode.RequestTimeout
            or HttpStatusCode.TooManyRequests
            || (int)statusCode >= 500;
}
