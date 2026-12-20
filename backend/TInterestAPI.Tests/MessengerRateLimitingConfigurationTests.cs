using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using System.Security.Claims;
using MessengerService.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class MessengerRateLimitingConfigurationTests
{
    [Fact]
    public void AddRateLimiting_RegistersUploadPolicyOptions()
    {
        var services = new ServiceCollection();
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["RateLimiting:UploadPermitLimit"] = "2",
                ["RateLimiting:UploadWindowSeconds"] = "30"
            })
            .Build();

        MessengerRateLimitingConfiguration.AddRateLimiting(
            services,
            configuration,
            isProduction: true);

        using var provider = services.BuildServiceProvider();
        Assert.NotNull(provider.GetRequiredService<IOptions<Microsoft.AspNetCore.RateLimiting.RateLimiterOptions>>().Value);
    }

    [Fact]
    public void PartitionKey_UsesRemoteAddress()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.11");

        Assert.Equal("ip:192.0.2.11", MessengerRateLimitingConfiguration.GetPartitionKey(context));
    }

    [Fact]
    public void PartitionKey_UsesAuthenticatedUserIdForUploadRequests()
    {
        var context = new DefaultHttpContext();
        context.Connection.RemoteIpAddress = System.Net.IPAddress.Parse("192.0.2.11");
        context.User = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, "user-456")],
            authenticationType: "test"));

        Assert.Equal("user:user-456", MessengerRateLimitingConfiguration.GetPartitionKey(context));
    }
}
