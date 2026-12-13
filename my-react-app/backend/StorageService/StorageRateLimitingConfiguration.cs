using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace StorageService;

public static class StorageRateLimitingConfiguration
{
    public const string InternalStoragePolicy = "internal-storage";

    public static void AddRateLimiting(
        IServiceCollection services,
        IConfiguration configuration,
        bool isProduction)
    {
        var configuredLimit = configuration.GetValue<int?>("RateLimiting:StoragePermitLimit");
        var permitLimit = configuredLimit is > 0 ? configuredLimit.Value : 240;
        var configuredWindow = configuration.GetValue<int?>("RateLimiting:StorageWindowSeconds");
        var windowSeconds = configuredWindow is > 0 ? configuredWindow.Value : 60;
        var apiKey = configuration["InternalAuth:ApiKey"];
        var messengerKey = configuration["InternalAuth:MessengerStorageApiKey"];

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy(InternalStoragePolicy, context =>
            {
                if (!isProduction)
                    return RateLimitPartition.GetNoLimiter("demo");

                var providedKey = context.Request.Headers["X-Internal-Api-Key"].ToString();
                var partitionKey = string.Equals(providedKey, apiKey, StringComparison.Ordinal)
                    ? "api"
                    : string.Equals(providedKey, messengerKey, StringComparison.Ordinal)
                        ? "messenger"
                        : "unknown";

                return RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey,
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = permitLimit,
                        Window = TimeSpan.FromSeconds(windowSeconds),
                        QueueLimit = 0,
                        AutoReplenishment = true
                    });
            });
        });
    }

    public static string GetCallerPartition(
        string providedKey,
        string? apiKey,
        string? messengerKey)
    {
        if (!string.IsNullOrWhiteSpace(apiKey) &&
            string.Equals(providedKey, apiKey, StringComparison.Ordinal))
            return "api";

        if (!string.IsNullOrWhiteSpace(messengerKey) &&
            string.Equals(providedKey, messengerKey, StringComparison.Ordinal))
            return "messenger";

        return "unknown";
    }
}
