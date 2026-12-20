namespace NotificationService.Services;

public static class NotificationProductionConfiguration
{
    public static void Validate(IConfiguration configuration, bool isProduction)
    {
        if (!isProduction)
            return;

        Require(configuration.GetConnectionString("DefaultConnection"), "ConnectionStrings:DefaultConnection");
        Require(configuration["Redis:Configuration"], "Redis:Configuration");
        RequireSecret(configuration["Jwt:Key"], "Jwt:Key", 32);
        Require(configuration["Jwt:Issuer"], "Jwt:Issuer");
        Require(configuration["Jwt:Audience"], "Jwt:Audience");
        RequireSecret(configuration["InternalAuth:ApiKey"], "InternalAuth:ApiKey", 16);
        RequireHttpsOrigins(configuration["CORS_ORIGINS"]);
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

    private static void RequireHttpsOrigins(string? value)
    {
        if (string.IsNullOrWhiteSpace(value) ||
            value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Any(origin => IsPlaceholder(origin) ||
                               !Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
                               uri.Scheme != "https" ||
                               uri.Host.Contains('*', StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "CORS_ORIGINS must contain one or more absolute HTTPS origins in Production.");
        }
    }

    private static bool IsPlaceholder(string value)
        => value.Contains("<", StringComparison.Ordinal) ||
           value.Contains("CHANGE_ME", StringComparison.OrdinalIgnoreCase) ||
           value.Equals("postgres", StringComparison.OrdinalIgnoreCase);
}
