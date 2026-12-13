using Microsoft.Extensions.Configuration;
using NotificationService.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class NotificationProductionConfigurationTests
{
    [Fact]
    public void DemoConfiguration_RemainsUnrestrictedByProductionValidation()
    {
        NotificationProductionConfiguration.Validate(
            new ConfigurationBuilder().Build(),
            isProduction: false);
    }

    [Fact]
    public void ProductionConfiguration_RejectsHttpCorsOrigin()
    {
        var configuration = CreateConfiguration("http://example.test");

        var error = Assert.Throws<InvalidOperationException>(
            () => NotificationProductionConfiguration.Validate(configuration, isProduction: true));

        Assert.Contains("CORS_ORIGINS", error.Message);
    }

    [Fact]
    public void ProductionConfiguration_AcceptsCompleteContract()
    {
        NotificationProductionConfiguration.Validate(
            CreateConfiguration("https://example.test"),
            isProduction: true);
    }

    private static IConfiguration CreateConfiguration(string corsOrigins)
        => new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=db;Database=notifications;Username=app;Password=secret",
                ["Redis:Configuration"] = "redis:6379,password=strong-secret,ssl=false",
                ["Jwt:Key"] = new string('a', 64),
                ["Jwt:Issuer"] = "TInterestAPI",
                ["Jwt:Audience"] = "TInterestUsers",
                ["InternalAuth:ApiKey"] = "api-key-value-1234",
                ["CORS_ORIGINS"] = corsOrigins
            })
            .Build();
}
