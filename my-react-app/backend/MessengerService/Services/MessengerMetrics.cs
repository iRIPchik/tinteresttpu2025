using Prometheus;

namespace MessengerService.Services;

public static class MessengerMetrics
{
    public static readonly Gauge OutboxPending = Metrics.CreateGauge(
        "tinterest_notification_outbox_pending",
        "Number of pending notification outbox events.");

    public static readonly Gauge OutboxOldestPendingAge = Metrics.CreateGauge(
        "tinterest_notification_outbox_oldest_pending_age_seconds",
        "Age in seconds of the oldest pending notification outbox event.");

    public static readonly Gauge OutboxDeadLetter = Metrics.CreateGauge(
        "tinterest_notification_outbox_dead_letter",
        "Number of notification outbox events in dead-letter state.");

    public static readonly Counter OutboxDeliveryAttempts = Metrics.CreateCounter(
        "tinterest_notification_outbox_delivery_attempts_total",
        "Notification outbox delivery attempts.",
        new CounterConfiguration { LabelNames = ["result"] });

    public static readonly Gauge ActiveSignalRConnections = Metrics.CreateGauge(
        "tinterest_signalr_active_connections",
        "Number of active SignalR client connections.");

    public static readonly Counter SuccessfulAttachmentUploads = Metrics.CreateCounter(
        "tinterest_attachment_uploads_total",
        "Number of successfully stored message attachments.");

    public static readonly Counter AttachmentUploadBytes = Metrics.CreateCounter(
        "tinterest_attachment_upload_bytes_total",
        "Total bytes accepted for successfully stored message attachments.");
}
