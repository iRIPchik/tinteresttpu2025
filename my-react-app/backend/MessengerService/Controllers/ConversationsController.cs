using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MessengerService.Data;
using MessengerService.Models;

namespace MessengerService.Controllers;

[ApiController]
[Route("api/conversations")]
[Authorize]
// Управление диалогами: список, просмотр и удаление текущего пользователя.
public class ConversationsController : ControllerBase
{
    private readonly MessengerDbContext _db;
    private readonly IWebHostEnvironment _environment;

    public ConversationsController(MessengerDbContext db, IWebHostEnvironment environment)
    {
        _db = db;
        _environment = environment;
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<ConversationDto>> GetConversation(Guid id)
    {
        // Возвращает диалог, если пользователь состоит в нем.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var conversation = await _db.Conversations
            .Include(c => c.Members)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (conversation == null)
        {
            return NotFound();
        }

        var isMember = conversation.Members.Any(m => m.UserId == userId);
        if (!isMember)
        {
            return Forbid();
        }

        var lastMessage = await _db.Messages
            .Where(m => m.ConversationId == id)
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .Select(m => new ConversationLastMessageDto(m.Id, m.SenderId, m.Text, m.CreatedAt))
            .FirstOrDefaultAsync();

        var dto = new ConversationDto(
            conversation.Id,
            conversation.CreatedAt,
            conversation.Members.Select(m => m.UserId).ToList(),
            lastMessage
        );

        return Ok(dto);
    }

    [HttpGet]
    public async Task<ActionResult<List<ConversationDto>>> GetMyConversations()
    {
        // Возвращает все диалоги, где есть текущий пользователь.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var conversationIds = await _db.ConversationMembers
            .Where(m => m.UserId == userId)
            .Select(m => m.ConversationId)
            .ToListAsync();

        if (conversationIds.Count == 0)
        {
            return Ok(new List<ConversationDto>());
        }

        var lastMessageRows = await _db.Messages
            .Where(m => conversationIds.Contains(m.ConversationId))
            .GroupBy(m => m.ConversationId)
            .Select(g => g
                .OrderByDescending(m => m.CreatedAt)
                .ThenByDescending(m => m.Id)
                .Select(m => new LastMessageRow
                {
                    ConversationId = m.ConversationId,
                    Id = m.Id,
                    SenderId = m.SenderId,
                    Text = m.Text,
                    CreatedAt = m.CreatedAt
                })
                .First())
            .ToListAsync();

        if (lastMessageRows.Count == 0)
        {
            return Ok(new List<ConversationDto>());
        }

        var lastMessageByConversation = lastMessageRows
            .ToDictionary(m => m.ConversationId, m => m);

        var conversationsWithMessages = lastMessageByConversation.Keys.ToList();

        var conversations = await _db.Conversations
            .Where(c => conversationsWithMessages.Contains(c.Id))
            .Include(c => c.Members)
            .ToListAsync();

        var result = conversations
            .Select(c => new ConversationDto(
                c.Id,
                c.CreatedAt,
                c.Members.Select(m => m.UserId).ToList(),
                lastMessageByConversation.TryGetValue(c.Id, out var lastMessage)
                    ? new ConversationLastMessageDto(lastMessage.Id, lastMessage.SenderId, lastMessage.Text, lastMessage.CreatedAt)
                    : null
            ))
            .ToList();

        return Ok(result);
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> DeleteConversation(Guid id)
    {
        // Удаляет диалог со всеми сообщениями и вложениями.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var conversation = await _db.Conversations
            .Include(c => c.Members)
            .Include(c => c.Messages)
            .ThenInclude(m => m.Attachments)
            .FirstOrDefaultAsync(c => c.Id == id);

        if (conversation == null)
        {
            return NotFound();
        }

        var isMember = conversation.Members.Any(m => m.UserId == userId);
        if (!isMember)
        {
            return Forbid();
        }

        var uploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads");
        var uploadsRootFull = Path.GetFullPath(uploadsRoot);
        var attachments = conversation.Messages.SelectMany(m => m.Attachments).ToList();
        foreach (var attachment in attachments)
        {
            if (string.IsNullOrWhiteSpace(attachment.RelativePath))
            {
                continue;
            }

            var relativePath = attachment.RelativePath.Replace('/', Path.DirectorySeparatorChar);
            var fullPath = Path.GetFullPath(Path.Combine(uploadsRoot, relativePath));
            if (!fullPath.StartsWith(uploadsRootFull, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }

        _db.MessageAttachments.RemoveRange(attachments);
        _db.Messages.RemoveRange(conversation.Messages);
        _db.ConversationMembers.RemoveRange(conversation.Members);
        _db.Conversations.Remove(conversation);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    private sealed class LastMessageRow
    {
        public Guid ConversationId { get; set; }
        public Guid Id { get; set; }
        public string SenderId { get; set; } = string.Empty;
        public string Text { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public record ConversationLastMessageDto(Guid Id, string SenderId, string Text, DateTime CreatedAt);
    public record ConversationDto(Guid Id, DateTime CreatedAt, List<string> ParticipantIds, ConversationLastMessageDto? LastMessage);
}
