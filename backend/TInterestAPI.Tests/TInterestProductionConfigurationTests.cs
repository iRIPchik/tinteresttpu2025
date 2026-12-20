using Microsoft.Extensions.Configuration;
using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class TInterestProductionConfigurationTests
{
    [Fact]
    public void DemoConfiguration_IsNotSubjectToProductionRequirements()
    {
        var configuration = new ConfigurationBuilder().Build();

        TInterestProductionConfiguration.Validate(configuration, isProduction: false);
    }

    [Fact]
    public void ProductionConfiguration_RejectsPlaceholderSecrets()
    {
        var configuration = CreateConfiguration(jwtKey: "<long-random-jwt-key>");

        var error = Assert.Throws<InvalidOperationException>(
            () => TInterestProductionConfiguration.Validate(configuration, isProduction: true));

        Assert.Contains("Jwt:Key", error.Message);
    }

    [Fact]
    public void ProductionConfiguration_RequiresExplicitCorsOrigins()
    {
        var configuration = CreateConfiguration(corsOrigins: null);

        var error = Assert.Throws<InvalidOperationException>(
            () => TInterestProductionConfiguration.Validate(configuration, isProduction: true));

        Assert.Contains("CORS_ORIGINS", error.Message);
    }

    [Fact]
    public void ProductionConfiguration_AcceptsCompleteContract()
    {
        TInterestProductionConfiguration.Validate(
            CreateConfiguration(),
            isProduction: true);
    }

    private static IConfiguration CreateConfiguration(
        string? jwtKey = null,
        string? corsOrigins = "https://example.test")
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] =
                    "Host=db;Port=5432;Database=tinterest;Username=app;Password=secret",
                ["Jwt:Key"] = jwtKey ?? "a".PadRight(64, 'a'),
                ["Jwt:Issuer"] = "TInterestAPI",
                ["Jwt:Audience"] = "TInterestUsers",
                ["NotificationService:BaseUrl"] = "http://notificationservice:7033",
                ["MessengerService:BaseUrl"] = "http://messenger:7032",
                ["StorageService:BaseUrl"] = "http://storageservice:7034",
                ["InternalAuth:ApiKey"] = "api-key-value-1234",
                ["NotificationService:InternalApiKey"] = "notification-key-1234",
                ["MessengerService:InternalApiKey"] = "messenger-key-1234",
                ["CORS_ORIGINS"] = corsOrigins
            })
            .Build();
}
