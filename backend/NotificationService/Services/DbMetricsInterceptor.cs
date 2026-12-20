using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Prometheus;

namespace NotificationService.Services;

public sealed class DbMetricsInterceptor : DbCommandInterceptor
{
    private static readonly Histogram Duration = Metrics.CreateHistogram(
        "notification_db_command_duration_seconds",
        "Database command duration in seconds.",
        new HistogramConfiguration { LabelNames = ["operation", "result"] });
    private static readonly Counter Commands = Metrics.CreateCounter(
        "notification_db_commands_total",
        "Database commands executed.",
        new CounterConfiguration { LabelNames = ["operation", "result"] });

    public override DbDataReader ReaderExecuted(DbCommand c, CommandExecutedEventData e, DbDataReader r) { Observe(c, e.Duration, "success"); return r; }
    public override ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand c, CommandExecutedEventData e, DbDataReader r, CancellationToken cancellationToken = default) { Observe(c, e.Duration, "success"); return ValueTask.FromResult(r); }
    public override int NonQueryExecuted(DbCommand c, CommandExecutedEventData e, int r) { Observe(c, e.Duration, "success"); return r; }
    public override ValueTask<int> NonQueryExecutedAsync(DbCommand c, CommandExecutedEventData e, int r, CancellationToken cancellationToken = default) { Observe(c, e.Duration, "success"); return ValueTask.FromResult(r); }
    public override object? ScalarExecuted(DbCommand c, CommandExecutedEventData e, object? r) { Observe(c, e.Duration, "success"); return r; }
    public override ValueTask<object?> ScalarExecutedAsync(DbCommand c, CommandExecutedEventData e, object? r, CancellationToken cancellationToken = default) { Observe(c, e.Duration, "success"); return ValueTask.FromResult(r); }
    public override void CommandFailed(DbCommand c, CommandErrorEventData e) => Observe(c, e.Duration, "error");
    public override Task CommandFailedAsync(DbCommand c, CommandErrorEventData e, CancellationToken cancellationToken = default) { Observe(c, e.Duration, "error"); return Task.CompletedTask; }

    private static void Observe(DbCommand command, TimeSpan duration, string result)
    {
        var operation = Classify(command.CommandText);
        Duration.WithLabels(operation, result).Observe(duration.TotalSeconds);
        Commands.WithLabels(operation, result).Inc();
    }
    public static string Classify(string? text)
    {
        var token = text?.TrimStart().Split([' ', '\r', '\n', '\t'], StringSplitOptions.RemoveEmptyEntries).FirstOrDefault();
        return token?.ToUpperInvariant() switch
        {
            "SELECT" => "select",
            "INSERT" => "insert",
            "UPDATE" => "update",
            "DELETE" => "delete",
            _ => string.IsNullOrWhiteSpace(token) ? "unknown" : "other"
        };
    }
}
