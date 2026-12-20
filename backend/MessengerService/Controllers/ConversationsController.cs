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
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 100;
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
    public async Task<ActionResult<List<ConversationDto>>> GetMyConversations(
        [FromQuery] int limit = DefaultPageSize,
        [FromQuery] DateTime? beforeActivityAt = null,
        [FromQuery] Guid? beforeId = null)
    {
        // Возвращает все диалоги, где есть текущий пользователь.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (beforeActivityAt.HasValue != beforeId.HasValue)
            return BadRequest("beforeActivityAt and beforeId must be provided together.");

        limit = Math.Clamp(limit, 1, MaxPageSize);

        var orderedConversationsQuery = _db.Conversations
            .AsNoTracking()
            .Where(c => c.Members.Any(m => m.UserId == userId))
            .Select(c => new
            {
                c.Id,
                ActivityAt = c.Messages
                    .OrderByDescending(m => m.CreatedAt)
                    .ThenByDescending(m => m.Id)
                    .Select(m => (DateTime?)m.CreatedAt)
                    .FirstOrDefault() ?? c.CreatedAt
            });

        if (beforeActivityAt.HasValue && beforeId.HasValue)
        {
            var cursorActivityAt = beforeActivityAt.Value;
            var cursorId = beforeId.Value;
            orderedConversationsQuery = orderedConversationsQuery.Where(c =>
                c.ActivityAt < cursorActivityAt ||
                (c.ActivityAt == cursorActivityAt && c.Id < cursorId));
        }

        var orderedConversationRows = await orderedConversationsQuery
            .OrderByDescending(c => c.ActivityAt)
            .ThenByDescending(c => c.Id)
            .Take(limit + 1)
            .ToListAsync();

        var hasMore = orderedConversationRows.Count > limit;
        if (hasMore)
            orderedConversationRows.RemoveAt(orderedConversationRows.Count - 1);

        var conversationIds = orderedConversationRows.Select(c => c.Id).ToArray();

        if (conversationIds.Length == 0)
        {
            Response.Headers["X-Has-More"] = "false";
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

        var lastMessageByConversation = lastMessageRows
            .ToDictionary(m => m.ConversationId, m => m);

        var conversations = await _db.Conversations
            .AsNoTracking()
            .Where(c => conversationIds.Contains(c.Id))
            .Include(c => c.Members)
            .ToListAsync();

        var conversationsById = conversations.ToDictionary(c => c.Id);
        var result = orderedConversationRows
            .Where(row => conversationsById.ContainsKey(row.Id))
            .Select(row =>
            {
                var conversation = conversationsById[row.Id];
                return new ConversationDto(
                    conversation.Id,
                    conversation.CreatedAt,
                    conversation.Members.Select(m => m.UserId).ToList(),
                    lastMessageByConversation.TryGetValue(conversation.Id, out var lastMessage)
                        ? new ConversationLastMessageDto(lastMessage.Id, lastMessage.SenderId, lastMessage.Text, lastMessage.CreatedAt)
                        : null
                );
            })
            .ToList();

        Response.Headers["X-Has-More"] = hasMore.ToString().ToLowerInvariant();
        if (hasMore && orderedConversationRows.Count > 0)
        {
            var cursorRow = orderedConversationRows[^1];
            Response.Headers["X-Next-Before-ActivityAt"] = cursorRow.ActivityAt.ToString("O");
            Response.Headers["X-Next-Before-Id"] = cursorRow.Id.ToString();
        }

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
