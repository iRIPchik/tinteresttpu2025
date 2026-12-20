using System.Diagnostics;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Prometheus;

namespace NotificationService.Services;

public sealed class RuntimeMetricsService : BackgroundService
{
    private static readonly Gauge WorkingSetBytes = Metrics.CreateGauge(
        "notification_runtime_working_set_bytes",
        "Process working set in bytes.");
    private static readonly Gauge GcHeapBytes = Metrics.CreateGauge(
        "notification_runtime_gc_heap_bytes",
        "Managed GC heap size in bytes.");
    private static readonly Gauge AvailableWorkerThreads = Metrics.CreateGauge(
        "notification_runtime_threadpool_available_worker_threads",
        "Available thread pool worker threads.");
    private static readonly Gauge AvailableIoThreads = Metrics.CreateGauge(
        "notification_runtime_threadpool_available_io_threads",
        "Available thread pool IO threads.");
    private static readonly Gauge HealthStatusGauge = Metrics.CreateGauge(
        "notification_runtime_health_status",
        "Health status: 1 healthy, 0 otherwise.");

    private readonly HealthCheckService _healthChecks;
    private readonly ILogger<RuntimeMetricsService> _logger;
    private readonly TimeSpan _interval;

    public RuntimeMetricsService(
        HealthCheckService healthChecks,
        IConfiguration configuration,
        ILogger<RuntimeMetricsService> logger)
    {
        _healthChecks = healthChecks;
        _logger = logger;
        _interval = TimeSpan.FromSeconds(Math.Max(
            5,
            configuration.GetValue("Observability:RuntimeMetricsIntervalSeconds", 15)));
    }

    public static RuntimeMetricsSnapshot ReadSnapshot()
    {
        using var process = Process.GetCurrentProcess();
        process.Refresh();
        ThreadPool.GetAvailableThreads(out var worker, out var io);
        return new RuntimeMetricsSnapshot(
            process.WorkingSet64,
            GC.GetGCMemoryInfo().HeapSizeBytes,
            worker,
            io);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var snapshot = ReadSnapshot();
                WorkingSetBytes.Set(snapshot.WorkingSetBytes);
                GcHeapBytes.Set(snapshot.GcHeapBytes);
                AvailableWorkerThreads.Set(snapshot.AvailableWorkerThreads);
                AvailableIoThreads.Set(snapshot.AvailableIoThreads);
                var health = await _healthChecks.CheckHealthAsync(stoppingToken);
                HealthStatusGauge.Set(health.Status == HealthStatus.Healthy ? 1 : 0);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                HealthStatusGauge.Set(0);
                _logger.LogWarning(ex, "Failed to collect runtime metrics.");
            }

            try
            {
                await Task.Delay(_interval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }
}

public readonly record struct RuntimeMetricsSnapshot(
    long WorkingSetBytes,
    long GcHeapBytes,
    int AvailableWorkerThreads,
    int AvailableIoThreads);
