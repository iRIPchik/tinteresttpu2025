using Prometheus;

namespace TInterestAPI.Services;

public static class BackendMetrics
{
    public static readonly Counter MatchingBatchRequests = Metrics.CreateCounter(
        "tinterest_matching_batch_requests_total",
        "Number of matching batch requests.");

    public static readonly Histogram MatchingBatchDuration = Metrics.CreateHistogram(
        "tinterest_matching_batch_duration_seconds",
        "Matching batch request duration in seconds.",
        new HistogramConfiguration
        {
            Buckets = Histogram.ExponentialBuckets(0.05, 2, 10)
        });

    public static readonly Histogram MatchingBatchSelected = Metrics.CreateHistogram(
        "tinterest_matching_batch_selected",
        "Number of profiles selected in matching batches.",
        new HistogramConfiguration
        {
            Buckets = [0, 1, 5, 10, 20, 50, 100]
        });

    public static readonly Counter ClusterRecalculations = Metrics.CreateCounter(
        "tinterest_cluster_recalculations_total",
        "Number of user cluster recalculations.");

    public static readonly Counter ClusterRecalculationFailures = Metrics.CreateCounter(
        "tinterest_cluster_recalculation_failures_total",
        "Number of failed user cluster recalculations.");
}
