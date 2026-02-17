namespace MessengerService.Dtos;

public record MessageAttachmentDto(
    Guid Id,
    string FileName,
    string ContentType,
    string Url,
    DateTime CreatedAt
);

public record MessageDto(
    Guid Id,
    Guid ConversationId,
    string SenderId,
    string Text,
    bool IsRead,
    DateTime CreatedAt,
    List<MessageAttachmentDto> Attachments
);
