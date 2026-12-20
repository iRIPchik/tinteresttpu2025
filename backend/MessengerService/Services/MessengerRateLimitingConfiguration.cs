using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;

namespace MessengerService.Services;

public static class MessengerRateLimitingConfiguration
{
    public const string UploadPolicy = "messenger-uploads";
    public const string InternalPolicy = "messenger-internal";

    public static void AddRateLimiting(
        IServiceCollection services,
        IConfiguration configuration,
        bool isProduction)
    {
        var permitLimit = GetPositiveInt(configuration, "RateLimiting:UploadPermitLimit", 20);
        var windowSeconds = GetPositiveInt(configuration, "RateLimiting:UploadWindowSeconds", 60);
        var internalPermitLimit = GetPositiveInt(configuration, "RateLimiting:InternalPermitLimit", 120);
        var internalWindowSeconds = GetPositiveInt(configuration, "RateLimiting:InternalWindowSeconds", 60);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(UploadPolicy, context =>
                CreateUploadPartition(
                    context,
                    isProduction,
                    permitLimit,
                    TimeSpan.FromSeconds(windowSeconds)));
            options.AddPolicy(InternalPolicy, context =>
                CreateUploadPartition(
                    context,
                    isProduction,
                    internalPermitLimit,
                    TimeSpan.FromSeconds(internalWindowSeconds)));
        });
    }

    public static RateLimitPartition<string> CreateUploadPartition(
        HttpContext context,
        bool isProduction,
        int permitLimit,
        TimeSpan window)
    {
        var partitionKey = GetPartitionKey(context);
        return isProduction
            ? RateLimitPartition.GetFixedWindowLimiter(
                partitionKey,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = permitLimit,
                    Window = window,
                    QueueLimit = 0,
                    AutoReplenishment = true
                })
            : RateLimitPartition.GetNoLimiter(partitionKey);
    }

    public static string GetPartitionKey(HttpContext context)
    {
        if (context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub");
            if (!string.IsNullOrWhiteSpace(userId))
                return $"user:{userId}";
        }

        return $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }

    private static int GetPositiveInt(IConfiguration configuration, string key, int fallback)
    {
        var value = configuration.GetValue<int?>(key);
        return value is > 0 ? value.Value : fallback;
    }
}
