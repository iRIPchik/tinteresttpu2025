using System.Security.Claims;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MessengerService.Data;
using MessengerService.Dtos;
using MessengerService.Helpers;
using MessengerService.Hubs;
using MessengerService.Models;
using Npgsql;

namespace MessengerService.Controllers;

[ApiController]
[Route("api/conversations/{conversationId:guid}/messages")]
[Authorize]
// Получение и отправка сообщений в диалоге.
public class MessagesController : ControllerBase
{
    private const string InternalApiKeyHeader = "X-Internal-Api-Key";
    private readonly MessengerDbContext _db;
    private readonly IHubContext<ChatHub> _hub;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<MessagesController> _logger;
    private readonly IWebHostEnvironment _environment;

    public MessagesController(
        MessengerDbContext db,
        IHubContext<ChatHub> hub,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<MessagesController> logger,
        IWebHostEnvironment environment)
    {
        _db = db;
        _hub = hub;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
        _environment = environment;
    }

    [HttpGet]
    public async Task<ActionResult<List<MessageDto>>> GetMessages(
        Guid conversationId, 
        [FromQuery] int? limit = null, 
        [FromQuery] DateTime? before = null)
    {
        // Возвращает сообщения диалога, если пользователь является участником.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isMember = await _db.ConversationMembers
            .AnyAsync(m => m.ConversationId == conversationId && m.UserId == userId);

        if (!isMember)
        {
            return Forbid();
        }

        var query = _db.Messages
            .Include(m => m.Attachments)
            .Where(m => m.ConversationId == conversationId);

        if (before.HasValue)
        {
            // Используем utc, если в бд utc
            query = query.Where(m => m.CreatedAt < before.Value);
        }

        List<Message> messages;

        if (limit.HasValue && limit.Value > 0)
        {
            // Берем последние N сообщений
            messages = await query
                .OrderByDescending(m => m.CreatedAt)
                .Take(limit.Value)
                .ToListAsync();
            
            messages.Reverse();
        }
        else
        {
            messages = await query
                .OrderBy(m => m.CreatedAt)
                .ToListAsync();
        }

        var result = messages.Select(MessageMapping.ToDto).ToList();
        return Ok(result);
    }

    [HttpPost]
    public async Task<ActionResult<MessageDto>> SendMessage(Guid conversationId, [FromBody] SendMessageRequest request)
    {
        // Сохраняет сообщение и рассылает его в SignalR-группу диалога.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isMember = await _db.ConversationMembers
            .AnyAsync(m => m.ConversationId == conversationId && m.UserId == userId);

        if (!isMember)
        {
            return Forbid();
        }

        var otherUserId = await _db.ConversationMembers
            .Where(m => m.ConversationId == conversationId && m.UserId != userId)
            .Select(m => m.UserId)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(otherUserId))
        {
            return Forbid();
        }

        if (await IsBlockedAsync(userId, otherUserId))
        {
            return StatusCode(403, "User is blocked.");
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest("Text is required.");
        }

        var message = new Message
        {
            ConversationId = conversationId,
            SenderId = userId,
            Text = request.Text.Trim()
        };

        _db.Messages.Add(message);
        await _db.SaveChangesAsync();

        var dto = MessageMapping.ToDto(message);

        await _hub.Clients.Group(conversationId.ToString()).SendAsync("message", dto);

        // Создаем уведомления для остальных участников диалога.
        await SendNotificationsAsync(conversationId, dto);

        return Ok(dto);
    }

    [HttpPost("with-attachment")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<MessageDto>> SendMessageWithAttachment(
        Guid conversationId,
        [FromForm] SendMessageWithAttachmentRequest request)
    {
        // Сохраняет сообщение и изображение в одном запросе.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest("Text is required.");
        }

        if (request.File == null || request.File.Length == 0)
        {
            return BadRequest("File is required.");
        }

        if (!request.File.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Only image files are allowed.");
        }

        var isMember = await _db.ConversationMembers
            .AnyAsync(m => m.ConversationId == conversationId && m.UserId == userId);

        if (!isMember)
        {
            return Forbid();
        }

        var otherUserId = await _db.ConversationMembers
            .Where(m => m.ConversationId == conversationId && m.UserId != userId)
            .Select(m => m.UserId)
            .FirstOrDefaultAsync();

        if (string.IsNullOrWhiteSpace(otherUserId))
        {
            return Forbid();
        }

        if (await IsBlockedAsync(userId, otherUserId))
        {
            return StatusCode(403, "User is blocked.");
        }

        var message = new Message
        {
            ConversationId = conversationId,
            SenderId = userId,
            Text = request.Text.Trim()
        };

        var uploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads");
        var tempRoot = Path.Combine(_environment.ContentRootPath, "uploads_tmp");
        Directory.CreateDirectory(tempRoot);

        var safeFileName = Path.GetFileName(request.File.FileName);
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var messageFolder = Path.Combine(uploadsRoot, "messages", message.Id.ToString("N"));
        var finalPath = Path.Combine(messageFolder, storedFileName);
        var tempPath = Path.Combine(tempRoot, $"{Guid.NewGuid():N}{extension}");

        try
        {
            await using var stream = System.IO.File.Create(tempPath);
            await request.File.CopyToAsync(stream);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to store attachment file.");
            return Problem("Failed to store attachment.");
        }

        var relativePath = Path.Combine("messages", message.Id.ToString("N"), storedFileName)
            .Replace('\\', '/');

        var attachment = new MessageAttachment
        {
            MessageId = message.Id,
            FileName = safeFileName,
            ContentType = request.File.ContentType,
            RelativePath = relativePath
        };

        message.Attachments.Add(attachment);

        await using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            _db.Messages.Add(message);
            await _db.SaveChangesAsync();

            Directory.CreateDirectory(messageFolder);
            System.IO.File.Move(tempPath, finalPath);

            await transaction.CommitAsync();
        }
        catch (Exception ex)
        {
            try
            {
                await transaction.RollbackAsync();
            }
            catch (Exception rollbackEx)
            {
                _logger.LogWarning(rollbackEx, "Failed to rollback message creation.");
            }

            TryDeleteFile(tempPath);
            TryDeleteFile(finalPath);
            _logger.LogWarning(ex, "Failed to store message with attachment.");
            return Problem("Failed to store message.");
        }

        var dto = MessageMapping.ToDto(message);

        await _hub.Clients.Group(conversationId.ToString()).SendAsync("message", dto);
        await SendNotificationsAsync(conversationId, dto);

        return Ok(dto);
    }

    [HttpPost("/api/conversations/direct/{otherUserId}/messages")]
    public async Task<ActionResult<MessageDto>> SendDirectMessage(
        string otherUserId,
        [FromBody] SendMessageRequest request)
    {
        // Отправляет сообщение в личный чат, создавая его при необходимости.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(otherUserId))
        {
            return BadRequest("UserId is required.");
        }

        if (string.Equals(otherUserId, userId, StringComparison.Ordinal))
        {
            return BadRequest("Cannot create a chat with yourself.");
        }

        if (await IsBlockedAsync(userId, otherUserId))
        {
            return StatusCode(403, "User is blocked.");
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest("Text is required.");
        }

        var message = new Message
        {
            SenderId = userId,
            Text = request.Text.Trim()
        };

        Conversation conversation;
        try
        {
            (conversation, _) = await SaveDirectMessageAsync(userId, otherUserId, message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to store direct message.");
            return Problem("Failed to store message.");
        }

        var dto = MessageMapping.ToDto(message);

        await _hub.Clients.Group(conversation.Id.ToString()).SendAsync("message", dto);
        await SendNotificationsAsync(conversation.Id, dto);

        return Ok(dto);
    }

    [HttpPost("/api/conversations/direct/{otherUserId}/messages/with-attachment")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<MessageDto>> SendDirectMessageWithAttachment(
        string otherUserId,
        [FromForm] SendMessageWithAttachmentRequest request)
    {
        // Отправляет сообщение с изображением в личный чат, создавая его при необходимости.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(otherUserId))
        {
            return BadRequest("UserId is required.");
        }

        if (string.Equals(otherUserId, userId, StringComparison.Ordinal))
        {
            return BadRequest("Cannot create a chat with yourself.");
        }

        if (await IsBlockedAsync(userId, otherUserId))
        {
            return StatusCode(403, "User is blocked.");
        }

        if (string.IsNullOrWhiteSpace(request.Text))
        {
            return BadRequest("Text is required.");
        }

        if (request.File == null || request.File.Length == 0)
        {
            return BadRequest("File is required.");
        }

        if (!request.File.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Only image files are allowed.");
        }

        var message = new Message
        {
            SenderId = userId,
            Text = request.Text.Trim()
        };

        var uploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads");
        var tempRoot = Path.Combine(_environment.ContentRootPath, "uploads_tmp");
        Directory.CreateDirectory(tempRoot);

        var safeFileName = Path.GetFileName(request.File.FileName);
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var messageFolder = Path.Combine(uploadsRoot, "messages", message.Id.ToString("N"));
        var finalPath = Path.Combine(messageFolder, storedFileName);
        var tempPath = Path.Combine(tempRoot, $"{Guid.NewGuid():N}{extension}");

        try
        {
            await using var stream = System.IO.File.Create(tempPath);
            await request.File.CopyToAsync(stream);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to store attachment file.");
            return Problem("Failed to store attachment.");
        }

        var relativePath = Path.Combine("messages", message.Id.ToString("N"), storedFileName)
            .Replace('\\', '/');

        var attachment = new MessageAttachment
        {
            MessageId = message.Id,
            FileName = safeFileName,
            ContentType = request.File.ContentType,
            RelativePath = relativePath
        };

        message.Attachments.Add(attachment);

        Conversation conversation;
        bool created;
        try
        {
            (conversation, created) = await SaveDirectMessageAsync(userId, otherUserId, message);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to store direct message.");
            TryDeleteFile(tempPath);
            return Problem("Failed to store message.");
        }

        try
        {
            Directory.CreateDirectory(messageFolder);
            System.IO.File.Move(tempPath, finalPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to finalize attachment file.");
            await CleanupFailedDirectMessageAsync(conversation, created, message);
            TryDeleteFile(tempPath);
            TryDeleteFile(finalPath);
            return Problem("Failed to store attachment.");
        }

        var dto = MessageMapping.ToDto(message);

        await _hub.Clients.Group(conversation.Id.ToString()).SendAsync("message", dto);
        await SendNotificationsAsync(conversation.Id, dto);

        return Ok(dto);
    }

    [HttpGet("/api/messages/search")]
    public async Task<ActionResult<List<MessageDto>>> SearchMessages([FromQuery] string query, [FromQuery] Guid? conversationId = null)
    {
        // Ищет сообщения по части текста в доступных диалогах пользователя.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(query))
        {
            return BadRequest("Query is required.");
        }

        var tokens = query
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        if (tokens.Length == 0)
        {
            return BadRequest("Query is required.");
        }

        var accessibleConversationIds = _db.ConversationMembers
            .Where(m => m.UserId == userId)
            .Select(m => m.ConversationId);

        var messagesQuery = _db.Messages
            .Include(m => m.Attachments)
            .Where(m => accessibleConversationIds.Contains(m.ConversationId));

        if (conversationId.HasValue)
        {
            messagesQuery = messagesQuery.Where(m => m.ConversationId == conversationId.Value);
        }

        foreach (var token in tokens)
        {
            var pattern = $"%{token}%";
            messagesQuery = messagesQuery.Where(m => EF.Functions.ILike(m.Text, pattern));
        }

        var messages = await messagesQuery
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        var result = messages.Select(MessageMapping.ToDto).ToList();
        return Ok(result);
    }

    [HttpPost("{messageId:guid}/attachments")]
    [Consumes("multipart/form-data")]
    public async Task<ActionResult<MessageAttachmentDto>> AddAttachment(
        Guid conversationId,
        Guid messageId,
        [FromForm] AddAttachmentRequest request)
    {
        // Прикрепляет изображение к сообщению отправителя.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        if (request.File == null || request.File.Length == 0)
        {
            return BadRequest("File is required.");
        }

        if (!request.File.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest("Only image files are allowed.");
        }

        var isMember = await _db.ConversationMembers
            .AnyAsync(m => m.ConversationId == conversationId && m.UserId == userId);

        if (!isMember)
        {
            return Forbid();
        }

        var message = await _db.Messages
            .FirstOrDefaultAsync(m => m.Id == messageId && m.ConversationId == conversationId);

        if (message == null)
        {
            return NotFound();
        }

        if (!string.Equals(message.SenderId, userId, StringComparison.Ordinal))
        {
            return Forbid();
        }

        var uploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads");
        var tempRoot = Path.Combine(_environment.ContentRootPath, "uploads_tmp");
        Directory.CreateDirectory(tempRoot);

        var safeFileName = Path.GetFileName(request.File.FileName);
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var messageFolder = Path.Combine(uploadsRoot, "messages", messageId.ToString("N"));
        var finalPath = Path.Combine(messageFolder, storedFileName);
        var tempPath = Path.Combine(tempRoot, $"{Guid.NewGuid():N}{extension}");

        try
        {
            await using var stream = System.IO.File.Create(tempPath);
            await request.File.CopyToAsync(stream);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to store attachment file.");
            return Problem("Failed to store attachment.");
        }

        var relativePath = Path.Combine("messages", messageId.ToString("N"), storedFileName)
            .Replace('\\', '/');

        var attachment = new MessageAttachment
        {
            MessageId = message.Id,
            FileName = safeFileName,
            ContentType = request.File.ContentType,
            RelativePath = relativePath
        };

        try
        {
            _db.MessageAttachments.Add(attachment);
            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to save attachment metadata.");
            TryDeleteFile(tempPath);
            return Problem("Failed to store attachment.");
        }

        try
        {
            Directory.CreateDirectory(messageFolder);
            System.IO.File.Move(tempPath, finalPath);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to finalize attachment file.");
            try
            {
                _db.MessageAttachments.Remove(attachment);
                await _db.SaveChangesAsync();
            }
            catch (Exception rollbackEx)
            {
                _logger.LogWarning(rollbackEx, "Failed to rollback attachment metadata.");
            }

            TryDeleteFile(tempPath);
            return Problem("Failed to store attachment.");
        }

        var dto = new MessageAttachmentDto(
            attachment.Id,
            attachment.FileName,
            attachment.ContentType,
            MessageMapping.BuildAttachmentUrl(attachment.RelativePath),
            attachment.CreatedAt);

        return Ok(dto);
    }

    private async Task<(Conversation conversation, bool created)> SaveDirectMessageAsync(
        string userId,
        string otherUserId,
        Message message)
    {
        var directKey = DirectConversationKey.Build(userId, otherUserId);
        var conversation = await _db.Conversations
            .FirstOrDefaultAsync(c => c.DirectKey == directKey);

        if (conversation != null)
        {
            message.ConversationId = conversation.Id;
            _db.Messages.Add(message);
            await _db.SaveChangesAsync();
            return (conversation, false);
        }

        conversation = new Conversation
        {
            DirectKey = directKey
        };

        conversation.Members.Add(new ConversationMember { UserId = userId });
        conversation.Members.Add(new ConversationMember { UserId = otherUserId });
        conversation.Messages.Add(message);

        _db.Conversations.Add(conversation);

        try
        {
            await _db.SaveChangesAsync();
            return (conversation, true);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            _db.ChangeTracker.Clear();
            conversation = await _db.Conversations
                .FirstOrDefaultAsync(c => c.DirectKey == directKey);

            if (conversation == null)
            {
                throw;
            }

            message.ConversationId = conversation.Id;
            _db.Messages.Add(message);
            await _db.SaveChangesAsync();
            return (conversation, false);
        }
    }

    private async Task CleanupFailedDirectMessageAsync(
        Conversation conversation,
        bool created,
        Message message)
    {
        try
        {
            _db.MessageAttachments.RemoveRange(message.Attachments);
            _db.Messages.Remove(message);

            if (created)
            {
                var members = await _db.ConversationMembers
                    .Where(m => m.ConversationId == conversation.Id)
                    .ToListAsync();

                _db.ConversationMembers.RemoveRange(members);
                _db.Conversations.Remove(conversation);
            }

            await _db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to cleanup direct message.");
        }
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        return ex.InnerException is PostgresException { SqlState: "23505" };
    }

    private static void TryDeleteFile(string path)
    {
        try
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
        catch
        {
            // Best-effort cleanup.
        }
    }

    private async Task SendNotificationsAsync(Guid conversationId, MessageDto message)
    {
        var apiKey = _configuration["NotificationService:InternalApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("NotificationService:InternalApiKey not configured, skipping notifications.");
            return;
        }

        var recipientIds = await _db.ConversationMembers
            .Where(m => m.ConversationId == conversationId && m.UserId != message.SenderId)
            .Select(m => m.UserId)
            .ToListAsync();

        if (recipientIds.Count == 0)
        {
            return;
        }

        var payload = JsonSerializer.Serialize(new
        {
            conversationId,
            messageId = message.Id,
            senderId = message.SenderId,
            text = message.Text,
            createdAt = message.CreatedAt
        });

        var client = _httpClientFactory.CreateClient("NotificationService");

        foreach (var recipientId in recipientIds)
        {
            var request = new InternalNotificationRequest(recipientId, "message_received", payload);
            using var httpRequest = new HttpRequestMessage(HttpMethod.Post, "/api/notifications/internal")
            {
                Content = JsonContent.Create(request)
            };

            httpRequest.Headers.Add("X-Internal-Api-Key", apiKey);

            try
            {
                var response = await client.SendAsync(httpRequest);
                if (!response.IsSuccessStatusCode)
                {
                    _logger.LogWarning("NotificationService responded with {StatusCode} for user {UserId}",
                        response.StatusCode, recipientId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Failed to send notification to NotificationService for user {UserId}", recipientId);
            }
        }
    }

    [HttpPut("read")]
    public async Task<IActionResult> MarkMessagesAsRead(Guid conversationId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var isMember = await _db.ConversationMembers
            .AnyAsync(m => m.ConversationId == conversationId && m.UserId == userId);

        if (!isMember)
        {
            return Forbid();
        }

        var unreadMessages = await _db.Messages
            .Where(m => m.ConversationId == conversationId && m.SenderId != userId && !m.IsRead)
            .ToListAsync();

        if (unreadMessages.Count == 0)
        {
            return Ok();
        }

        foreach (var message in unreadMessages)
        {
            message.IsRead = true;
        }

        await _db.SaveChangesAsync();

        await _hub.Clients.Group(conversationId.ToString()).SendAsync("messagesRead", conversationId);
        
        return Ok();
    }

    private async Task<bool> IsBlockedAsync(string userId, string otherUserId)
    {
        var apiKey = _configuration["TInterestApi:InternalApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("TInterestApi:InternalApiKey not configured, skipping block check.");
            return false;
        }

        var client = _httpClientFactory.CreateClient("TInterestApi");
        var url =
            $"/api/likes/internal/blocks/exists?userId={Uri.EscapeDataString(userId)}&otherUserId={Uri.EscapeDataString(otherUserId)}";

        using var httpRequest = new HttpRequestMessage(HttpMethod.Get, url);
        httpRequest.Headers.Add(InternalApiKeyHeader, apiKey);

        try
        {
            var response = await client.SendAsync(httpRequest);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning(
                    "TInterestApi responded with {StatusCode} while checking block for {UserId} and {OtherUserId}",
                    response.StatusCode,
                    userId,
                    otherUserId);
                return false;
            }

            var result = await response.Content.ReadFromJsonAsync<BlockCheckResponse>();
            return result?.Blocked ?? false;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to check block status for {UserId} and {OtherUserId}", userId, otherUserId);
            return false;
        }
    }

    public record SendMessageRequest(string Text);
    public class SendMessageWithAttachmentRequest
    {
        public string Text { get; set; } = string.Empty;
        public IFormFile? File { get; set; }
    }
    public class AddAttachmentRequest
    {
        public IFormFile? File { get; set; }
    }
    public record InternalNotificationRequest(string UserId, string Type, string? PayloadJson);
    public record BlockCheckResponse(bool Blocked);
}
