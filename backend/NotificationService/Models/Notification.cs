namespace NotificationService.Models;

public class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string UserId { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string? PayloadJson { get; set; }
    public string? SourceKey { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
