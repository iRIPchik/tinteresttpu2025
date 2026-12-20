namespace MessengerService.Models;

public class OutboxMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string EventType { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public DateTime AvailableAt { get; set; } = DateTime.UtcNow;
    public DateTime? LockedUntil { get; set; }
    public int Attempts { get; set; }
    public bool IsDeadLetter { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public string? LastError { get; set; }
}
