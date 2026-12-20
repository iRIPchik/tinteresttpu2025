using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace NotificationService.Services;

public static class NotificationRateLimitingConfiguration
{
    public const string InternalPolicy = "notification-internal";

    public static void AddRateLimiting(
        IServiceCollection services,
        IConfiguration configuration,
        bool isProduction)
    {
        var permitLimit = configuration.GetValue<int?>("RateLimiting:InternalPermitLimit");
        var windowSeconds = configuration.GetValue<int?>("RateLimiting:InternalWindowSeconds");
        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(InternalPolicy, context =>
            {
                var partition = context.Request.Headers["X-Internal-Api-Key"].ToString();
                return isProduction
                    ? RateLimitPartition.GetFixedWindowLimiter(
                        string.IsNullOrWhiteSpace(partition) ? "unknown" : "internal",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = permitLimit is > 0 ? permitLimit.Value : 120,
                            Window = TimeSpan.FromSeconds(windowSeconds is > 0 ? windowSeconds.Value : 60),
                            QueueLimit = 0,
                            AutoReplenishment = true
                        })
                    : RateLimitPartition.GetNoLimiter("demo");
            });
        });
    }
}
