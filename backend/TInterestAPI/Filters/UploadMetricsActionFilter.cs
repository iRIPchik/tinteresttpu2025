using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Filters;
using Prometheus;

namespace TInterestAPI.Filters;

public sealed class UploadMetricsActionFilter : IAsyncActionFilter
{
    private static readonly Counter Requests = Metrics.CreateCounter(
        "tinterest_avatar_upload_requests_total",
        "Avatar upload requests grouped by HTTP result class.",
        new CounterConfiguration { LabelNames = ["result"] });
    private static readonly Counter RequestBytes = Metrics.CreateCounter(
        "tinterest_avatar_upload_request_bytes_total",
        "Bytes received by the avatar upload endpoint.");
    private static readonly Histogram Duration = Metrics.CreateHistogram(
        "tinterest_avatar_upload_duration_seconds",
        "Avatar upload endpoint duration in seconds.",
        new HistogramConfiguration { Buckets = Histogram.ExponentialBuckets(0.05, 2, 10) });

    public async Task OnActionExecutionAsync(
        ActionExecutingContext context,
        ActionExecutionDelegate next)
    {
        var stopwatch = Stopwatch.StartNew();
        var bytes = context.HttpContext.Request.ContentLength ?? 0;
        RequestBytes.Inc(bytes);
        try
        {
            var executed = await next();
            var statusCode = executed.HttpContext.Response.StatusCode;
            Requests.WithLabels(statusCode switch
            {
                >= 200 and < 300 => "success",
                >= 400 and < 500 => "client_error",
                >= 500 => "server_error",
                _ => "other"
            }).Inc();
        }
        catch
        {
            Requests.WithLabels("exception").Inc();
            throw;
        }
        finally
        {
            stopwatch.Stop();
            Duration.Observe(stopwatch.Elapsed.TotalSeconds);
        }
    }
}
