using MessengerService.Dtos;
using MessengerService.Models;

namespace MessengerService.Helpers;

public static class MessageMapping
{
    private const string UploadsRequestPath = "/uploads";

    public static MessageDto ToDto(Message message)
    {
        var attachments = message.Attachments?
            .Select(a => new MessageAttachmentDto(
                a.Id,
                a.FileName,
                a.ContentType,
                BuildAttachmentUrl(a.RelativePath),
                a.CreatedAt))
            .ToList() ?? new List<MessageAttachmentDto>();

        return new MessageDto(
            message.Id,
            message.ConversationId,
            message.SenderId,
            message.Text,
            message.IsRead,
            message.CreatedAt,
            attachments);
    }

    public static string BuildAttachmentUrl(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return string.Empty;
        }

        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        return $"{UploadsRequestPath}/{normalized}";
    }
}
