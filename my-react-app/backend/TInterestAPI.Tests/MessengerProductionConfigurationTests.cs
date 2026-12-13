using MessengerService.Services;
using Microsoft.Extensions.Configuration;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class MessengerProductionConfigurationTests
{
    [Fact]
    public void DemoConfiguration_RemainsUnrestrictedByProductionValidation()
    {
        MessengerProductionConfiguration.Validate(
            new ConfigurationBuilder().Build(),
            isProduction: false);
    }

    [Fact]
    public void ProductionConfiguration_RejectsMissingJwtIssuer()
    {
        var configuration = CreateConfiguration(jwtIssuer: null);

        var error = Assert.Throws<InvalidOperationException>(
            () => MessengerProductionConfiguration.Validate(configuration, isProduction: true));

        Assert.Contains("Jwt:Issuer", error.Message);
    }

    [Fact]
    public void ProductionConfiguration_RequiresHttpsCorsOrigins()
    {
        var configuration = CreateConfiguration(corsOrigins: "http://example.test");

        var error = Assert.Throws<InvalidOperationException>(
            () => MessengerProductionConfiguration.Validate(configuration, isProduction: true));

        Assert.Contains("CORS_ORIGINS", error.Message);
    }

    [Fact]
    public void ProductionConfiguration_AcceptsCompleteContract()
    {
        MessengerProductionConfiguration.Validate(
            CreateConfiguration(),
            isProduction: true);
    }

    private static IConfiguration CreateConfiguration(
        string? jwtIssuer = "TInterestAPI",
        string? corsOrigins = "https://example.test")
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=db;Database=messenger;Username=app;Password=secret",
                ["Redis:Configuration"] = "redis:6379,password=strong-secret,ssl=false",
                ["Jwt:Key"] = new string('a', 64),
                ["Jwt:Issuer"] = jwtIssuer,
                ["Jwt:Audience"] = "TInterestUsers",
                ["NotificationService:BaseUrl"] = "http://notificationservice:7033",
                ["TInterestApi:BaseUrl"] = "http://api:7031",
                ["StorageService:BaseUrl"] = "http://storageservice:7034",
                ["NotificationService:InternalApiKey"] = "notification-key-1234",
                ["TInterestApi:InternalApiKey"] = "tinterest-key-1234",
                ["StorageService:InternalApiKey"] = "storage-key-1234",
                ["InternalAuth:ApiKey"] = "api-key-value-1234",
                ["CORS_ORIGINS"] = corsOrigins
            })
            .Build();
}
