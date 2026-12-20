namespace StorageService;

public static class StorageProductionConfiguration
{
    public static void Validate(IConfiguration configuration, bool isProduction)
    {
        if (!isProduction)
            return;

        if (!configuration.GetValue("Security:RequireInternalStorageAuth", false))
            throw new InvalidOperationException(
                "Security:RequireInternalStorageAuth must be true in Production.");

        if (!configuration.GetValue("Security:RequireStorageOwnerAuthorization", false))
            throw new InvalidOperationException(
                "Security:RequireStorageOwnerAuthorization must be true in Production.");

        if (string.IsNullOrWhiteSpace(configuration["InternalAuth:ApiKey"]))
            throw new InvalidOperationException("InternalAuth:ApiKey must be configured in Production.");

        if (string.IsNullOrWhiteSpace(configuration["InternalAuth:MessengerStorageApiKey"]))
            throw new InvalidOperationException(
                "InternalAuth:MessengerStorageApiKey must be configured in Production.");
    }
}
