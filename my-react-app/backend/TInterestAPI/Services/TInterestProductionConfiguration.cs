namespace TInterestAPI.Services;

public static class TInterestProductionConfiguration
{
    public static void Validate(IConfiguration configuration, bool isProduction)
    {
        if (!isProduction)
            return;

        Require(configuration.GetConnectionString("DefaultConnection"), "ConnectionStrings:DefaultConnection");
        RequireSecret(configuration["Jwt:Key"], "Jwt:Key", minimumLength: 32);
        Require(configuration["Jwt:Issuer"], "Jwt:Issuer");
        Require(configuration["Jwt:Audience"], "Jwt:Audience");
        RequireUri(configuration["NotificationService:BaseUrl"], "NotificationService:BaseUrl");
        RequireUri(configuration["MessengerService:BaseUrl"], "MessengerService:BaseUrl");
        RequireUri(configuration["StorageService:BaseUrl"], "StorageService:BaseUrl");
        RequireSecret(configuration["InternalAuth:ApiKey"], "InternalAuth:ApiKey", minimumLength: 16);
        RequireSecret(
            configuration["NotificationService:InternalApiKey"],
            "NotificationService:InternalApiKey",
            minimumLength: 16);
        RequireSecret(
            configuration["MessengerService:InternalApiKey"],
            "MessengerService:InternalApiKey",
            minimumLength: 16);

        var origins = configuration["CORS_ORIGINS"];
        if (string.IsNullOrWhiteSpace(origins) ||
            origins.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(origin => IsPlaceholder(origin) ||
                               !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                               uri.Scheme != "https" ||
                               uri.Host.Contains('*', StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "CORS_ORIGINS must contain one or more absolute HTTP(S) origins in Production.");
        }
    }

    private static void Require(string? value, string key)
    {
        if (string.IsNullOrWhiteSpace(value) || IsPlaceholder(value))
            throw new InvalidOperationException($"{key} must be configured in Production.");
    }

    private static void RequireSecret(string? value, string key, int minimumLength)
    {
        Require(value, key);
        if (value!.Length < minimumLength)
            throw new InvalidOperationException($"{key} must be at least {minimumLength} characters in Production.");
    }

    private static void RequireUri(string? value, string key)
    {
        Require(value, key);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("http" or "https"))
        {
            throw new InvalidOperationException($"{key} must be an absolute HTTP(S) URL in Production.");
        }
    }

    private static bool IsPlaceholder(string value)
        => value.Contains("<", StringComparison.Ordinal) ||
           value.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase) ||
           value.Equals("postgres", StringComparison.OrdinalIgnoreCase);
}
