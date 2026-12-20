using MessengerService.Services;
using Microsoft.Extensions.Configuration;
using NotificationService.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class SignalRConfigurationTests
{
    [Fact]
    public void MessengerDemo_AllowsMissingRedis()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.Null(MessengerSignalRConfiguration.GetRedisBackplaneConfiguration(configuration, false));
    }

    [Fact]
    public void MessengerProduction_RequiresRedis()
    {
        var configuration = new ConfigurationBuilder().Build();

        Assert.Throws<InvalidOperationException>(() =>
            MessengerSignalRConfiguration.GetRedisBackplaneConfiguration(configuration, true));
    }

    [Fact]
    public void NotificationProduction_ReturnsConfiguredRedis()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Redis:Configuration"] = "redis:6379,password=secret"
            })
            .Build();

        Assert.Equal(
            "redis:6379,password=secret",
            NotificationSignalRConfiguration.GetRedisBackplaneConfiguration(configuration, true));
    }
}
