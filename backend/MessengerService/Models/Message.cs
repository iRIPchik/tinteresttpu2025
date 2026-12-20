namespace MessengerService.Models;

public class Message
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid? ClientOperationId { get; set; }
    public Guid ConversationId { get; set; }
    public Conversation? Conversation { get; set; }

    public string SenderId { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<MessageAttachment> Attachments { get; set; } = new List<MessageAttachment>();
}
