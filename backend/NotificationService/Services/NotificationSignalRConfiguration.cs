namespace NotificationService.Services;

public static class NotificationSignalRConfiguration
{
    public static string? GetRedisBackplaneConfiguration(
        IConfiguration configuration,
        bool isProduction)
    {
        var redisConfiguration = configuration["Redis:Configuration"];
        if (isProduction && string.IsNullOrWhiteSpace(redisConfiguration))
        {
            throw new InvalidOperationException(
                "Redis:Configuration must be configured in Production for SignalR scale-out.");
        }

        return string.IsNullOrWhiteSpace(redisConfiguration) ? null : redisConfiguration;
    }
}
