using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Prometheus;

namespace TInterestAPI.Services;

public sealed class DbMetricsInterceptor : DbCommandInterceptor
{
    private static readonly Histogram Duration = Metrics.CreateHistogram(
        "tinterest_db_command_duration_seconds",
        "Database command duration in seconds.",
        new HistogramConfiguration { LabelNames = ["operation", "result"] });
    private static readonly Counter Commands = Metrics.CreateCounter(
        "tinterest_db_commands_total",
        "Database commands executed.",
        new CounterConfiguration { LabelNames = ["operation", "result"] });

    public override DbDataReader ReaderExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result)
    {
        Observe(command, eventData.Duration, "success");
        return result;
    }

    public override ValueTask<DbDataReader> ReaderExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        DbDataReader result,
        CancellationToken cancellationToken = default)
    {
        Observe(command, eventData.Duration, "success");
        return ValueTask.FromResult(result);
    }

    public override int NonQueryExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result)
    {
        Observe(command, eventData.Duration, "success");
        return result;
    }

    public override ValueTask<int> NonQueryExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        Observe(command, eventData.Duration, "success");
        return ValueTask.FromResult(result);
    }

    public override object? ScalarExecuted(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result)
    {
        Observe(command, eventData.Duration, "success");
        return result;
    }

    public override ValueTask<object?> ScalarExecutedAsync(
        DbCommand command,
        CommandExecutedEventData eventData,
        object? result,
        CancellationToken cancellationToken = default)
    {
        Observe(command, eventData.Duration, "success");
        return ValueTask.FromResult(result);
    }

    public override void CommandFailed(DbCommand command, CommandErrorEventData eventData)
        => Observe(command, eventData.Duration, "error");

    public override Task CommandFailedAsync(
        DbCommand command,
        CommandErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        Observe(command, eventData.Duration, "error");
        return Task.CompletedTask;
    }

    private static void Observe(DbCommand command, TimeSpan duration, string result)
    {
        var operation = Classify(command.CommandText);
        Duration.WithLabels(operation, result).Observe(duration.TotalSeconds);
        Commands.WithLabels(operation, result).Inc();
    }

    public static string Classify(string? commandText)
    {
        if (string.IsNullOrWhiteSpace(commandText))
            return "unknown";

        var firstToken = commandText
            .TrimStart()
            .Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault();
        return firstToken?.ToUpperInvariant() switch
        {
            "SELECT" => "select",
            "INSERT" => "insert",
            "UPDATE" => "update",
            "DELETE" => "delete",
            _ => "other"
        };
    }
}
