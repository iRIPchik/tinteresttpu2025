using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System.Security.Claims;

namespace TInterestAPI.Services;

public static class RateLimitingConfiguration
{
    public const string AuthenticationPolicy = "authentication";
    public const string UploadPolicy = "uploads";

    public static void AddApiRateLimiting(
        IServiceCollection services,
        IConfiguration configuration,
        bool isProduction)
    {
        var authPermitLimit = GetPositiveInt(configuration, "RateLimiting:AuthPermitLimit", 10);
        var authWindowSeconds = GetPositiveInt(configuration, "RateLimiting:AuthWindowSeconds", 60);
        var uploadPermitLimit = GetPositiveInt(configuration, "RateLimiting:UploadPermitLimit", 20);
        var uploadWindowSeconds = GetPositiveInt(configuration, "RateLimiting:UploadWindowSeconds", 60);

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(AuthenticationPolicy, context =>
                CreatePartition(
                    context,
                    isProduction,
                    authPermitLimit,
                    TimeSpan.FromSeconds(authWindowSeconds),
                    preferAuthenticatedUser: false));
            options.AddPolicy(UploadPolicy, context =>
                CreatePartition(
                    context,
                    isProduction,
                    uploadPermitLimit,
                    TimeSpan.FromSeconds(uploadWindowSeconds)));
        });
    }

    public static RateLimitPartition<string> CreatePartition(
        HttpContext context,
        bool isProduction,
        int permitLimit,
        TimeSpan window,
        bool preferAuthenticatedUser = true)
    {
        var partitionKey = GetPartitionKey(context, preferAuthenticatedUser);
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

    public static string GetPartitionKey(HttpContext context, bool preferAuthenticatedUser = true)
    {
        if (preferAuthenticatedUser && context.User.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier)
                ?? context.User.FindFirstValue("sub");
            if (!string.IsNullOrWhiteSpace(userId))
                return $"user:{userId}";
        }

        return $"ip:{context.Connection.RemoteIpAddress?.ToString() ?? "unknown"}";
    }

    private static int GetPositiveInt(
        IConfiguration configuration,
        string key,
        int fallback)
    {
        var value = configuration.GetValue<int?>(key);
        return value is > 0 ? value.Value : fallback;
    }
}
