using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Prometheus;

namespace TInterestAPI.Services;

public sealed class DbConnectionMetricsInterceptor : DbConnectionInterceptor
{
    private static readonly Gauge ActiveConnections = Metrics.CreateGauge(
        "tinterest_db_connections_active",
        "Number of database connections currently checked out by the process.");
    private static readonly Gauge MaximumPoolSize = Metrics.CreateGauge(
        "tinterest_db_connections_max",
        "Configured maximum database pool size for the process.");
    private static readonly Counter ConnectionFailures = Metrics.CreateCounter(
        "tinterest_db_connection_failures_total",
        "Database connection open failures.");
    private static readonly ConcurrentDictionary<DbConnection, byte> OpenConnections = new();

    public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
    {
        OpenConnections.TryAdd(connection, 0);
        ActiveConnections.Set(OpenConnections.Count);
        UpdateMaximumPoolSize(connection);
    }

    public override Task ConnectionOpenedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData,
        CancellationToken cancellationToken = default)
    {
        ConnectionOpened(connection, eventData);
        return Task.CompletedTask;
    }

    public override void ConnectionClosed(DbConnection connection, ConnectionEndEventData eventData)
    {
        OpenConnections.TryRemove(connection, out _);
        ActiveConnections.Set(OpenConnections.Count);
    }

    public override Task ConnectionClosedAsync(
        DbConnection connection,
        ConnectionEndEventData eventData)
    {
        ConnectionClosed(connection, eventData);
        return Task.CompletedTask;
    }

    public override void ConnectionFailed(DbConnection connection, ConnectionErrorEventData eventData)
        => ConnectionFailures.Inc();

    public override Task ConnectionFailedAsync(
        DbConnection connection,
        ConnectionErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        ConnectionFailures.Inc();
        return Task.CompletedTask;
    }

    private static void UpdateMaximumPoolSize(DbConnection connection)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = connection.ConnectionString };
        if (builder.TryGetValue("Maximum Pool Size", out var value) &&
            int.TryParse(value?.ToString(), out var maximum) &&
            maximum > 0)
        {
            MaximumPoolSize.Set(maximum);
        }
    }
}
