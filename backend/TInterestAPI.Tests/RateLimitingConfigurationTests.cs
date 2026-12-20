using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using System.Threading.RateLimiting;
using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class RateLimitingConfigurationTests
{
    [Fact]
    public void PartitionKey_UsesRemoteAddress()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.10");

        Assert.Equal("ip:192.0.2.10", RateLimitingConfiguration.GetPartitionKey(context));
    }

    [Fact]
    public void PartitionKey_UsesRemoteAddressForAnonymousRequests()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.10");

        Assert.Equal("ip:192.0.2.10", RateLimitingConfiguration.GetPartitionKey(context));
    }

    [Fact]
    public void PartitionKey_UsesAuthenticatedUserIdForUserScopedRequests()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.10");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "user-123")],
            authenticationType: "test"));

        Assert.Equal("user:user-123", RateLimitingConfiguration.GetPartitionKey(context));
    }

    [Fact]
    public void AddApiRateLimiting_RegistersRateLimiterOptions()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:AuthPermitLimit"] = "3",
                ["RateLimiting:AuthWindowSeconds"] = "15",
                ["RateLimiting:UploadPermitLimit"] = "2",
                ["RateLimiting:UploadWindowSeconds"] = "30"
            })
            .Build();

        RateLimitingConfiguration.AddApiRateLimiting(services, configuration, isProduction: true);

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IOptions<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>>().Value);
    }

    [Fact]
    public void ProductionAuthenticationPolicy_RejectsRequestOverConfiguredLimit()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.20");
        var partition = RateLimitingConfiguration.CreatePartition(
            context,
            isProduction: true,
            permitLimit: 1,
            window: TimeSpan.FromMinutes(1));
        using var limiter = partition.Factory(partition.PartitionKey);

        Assert.True(limiter.AttemptAcquire().IsAcquired);
        Assert.False(limiter.AttemptAcquire().IsAcquired);
    }

    [Fact]
    public void DemoAuthenticationPolicy_DoesNotThrottle()
    {
        var context = new DefaultHttpContext();
        var partition = RateLimitingConfiguration.CreatePartition(
            context,
            isProduction: false,
            permitLimit: 1,
            window: TimeSpan.FromMinutes(1));
        using var limiter = partition.Factory(partition.PartitionKey);

        Assert.True(limiter.AttemptAcquire().IsAcquired);
        Assert.True(limiter.AttemptAcquire().IsAcquired);
    }
}
