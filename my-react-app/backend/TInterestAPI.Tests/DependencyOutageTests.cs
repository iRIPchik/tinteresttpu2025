using System.Data.Common;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Npgsql;
using StackExchange.Redis;
using ApiRedisHealthCheck = TInterestAPI.Services.RedisConnectivityHealthCheck;
using MessengerRedisHealthCheck = MessengerService.Services.RedisConnectivityHealthCheck;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class DependencyOutageTests
{
    [Fact]
    public async Task PostgreSqlOutage_IsObservedAsConnectionFailure()
    {
        await using var connection = new NpgsqlConnection(
            "Host=127.0.0.1;Port=65439;Database=unavailable;Username=unavailable;Password=unavailable;Timeout=1;Command Timeout=1");

        await Assert.ThrowsAnyAsync<DbException>(
            () => connection.OpenAsync());
    }

    [Fact]
    public async Task ApiRedisHealthCheck_ReportsUnhealthyWhenRedisIsUnavailable()
    {
        await using var redis = await ConnectToUnavailableRedisAsync();
        var result = await new ApiRedisHealthCheck(redis)
            .CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    [Fact]
    public async Task MessengerRedisHealthCheck_ReportsUnhealthyWhenRedisIsUnavailable()
    {
        await using var redis = await ConnectToUnavailableRedisAsync();
        var result = await new MessengerRedisHealthCheck(redis)
            .CheckHealthAsync(new HealthCheckContext());

        Assert.Equal(HealthStatus.Unhealthy, result.Status);
    }

    private static Task<ConnectionMultiplexer> ConnectToUnavailableRedisAsync()
        => Task.Run(() => ConnectionMultiplexer.Connect(new ConfigurationOptions
        {
            EndPoints = { "127.0.0.1:63999" },
            AbortOnConnectFail = false,
            ConnectRetry = 0,
            ConnectTimeout = 200,
            SyncTimeout = 200,
            AsyncTimeout = 200
        }));
}
