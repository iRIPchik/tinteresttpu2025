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
    private const int MaxMessageTextLength = 2000;
    private const int MaxSearchQueryLength = 200;
    private const long MaxAttachmentBytes = 5 * 1024 * 1024;
    private const long MaxAttachmentRequestBytes = MaxAttachmentBytes + (512 * 1024);
    private static readonly HashSet<string> AllowedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg",
        ".jpeg",
        ".png",
        ".gif",
        ".webp"
    };
    private static readonly HashSet<string> AllowedImageContentTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg",
        "image/jpg",
        "image/png",
        "image/gif",
        "image/webp"
    };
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
    public async Task<ActionResult<List<MessageDto>>> GetMessages(Guid conversationId)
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

        var messages = await _db.Messages
            .Include(m => m.Attachments)
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAt)
            .ToListAsync();

        var result = messages.Select(MessageMapping.ToDto).ToList();
        return Ok(result);
    }

    [HttpPut("read")]
    public async Task<IActionResult> MarkMessagesAsRead(Guid conversationId)
    {
        // Помечает входящие сообщения текущего пользователя как прочитанные.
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
            return NoContent();
        }

        foreach (var message in unreadMessages)
        {
            message.IsRead = true;
        }

        await _db.SaveChangesAsync();
        return NoContent();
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

        if (!TryNormalizeMessageText(request.Text, out var normalizedText, out var textError))
        {
            return BadRequest(textError);
        }

        var message = new Message
        {
            ConversationId = conversationId,
            SenderId = userId,
            Text = normalizedText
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
    [RequestSizeLimit(MaxAttachmentRequestBytes)]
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

        string normalizedText = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.Text))
        {
            if (!TryNormalizeMessageText(request.Text, out normalizedText, out var textError))
            {
                return BadRequest(textError);
            }
        }

        if (!TryValidateImageUpload(request.File, out var fileError))
        {
            return BadRequest(fileError);
        }
        var file = request.File!;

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
            Text = normalizedText
        };

        var uploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads");
        var tempRoot = Path.Combine(_environment.ContentRootPath, "uploads_tmp");
        Directory.CreateDirectory(tempRoot);

        var safeFileName = Path.GetFileName(file.FileName);
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var messageFolder = Path.Combine(uploadsRoot, "messages", message.Id.ToString("N"));
        var finalPath = Path.Combine(messageFolder, storedFileName);
        var tempPath = Path.Combine(tempRoot, $"{Guid.NewGuid():N}{extension}");

        try
        {
            await using var stream = System.IO.File.Create(tempPath);
            await file.CopyToAsync(stream);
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
            ContentType = file.ContentType,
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

            var client = _httpClientFactory.CreateClient("StorageService");
            try
            {
                using var content = new MultipartFormDataContent();
                using var fileStream = System.IO.File.OpenRead(finalPath);
                using var streamContent = new StreamContent(fileStream);
                content.Add(streamContent, "file", storedFileName);
                await client.PostAsync($"/api/storage/upload?folder=uploads&subfolder=messages/{message.Id:N}&preserveFileName=true", content);
            }
            catch { /* best effort */ }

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

        if (!TryNormalizeMessageText(request.Text, out var normalizedText, out var textError))
        {
            return BadRequest(textError);
        }

        var message = new Message
        {
            SenderId = userId,
            Text = normalizedText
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
    [RequestSizeLimit(MaxAttachmentRequestBytes)]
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

        string normalizedText = string.Empty;
        if (!string.IsNullOrWhiteSpace(request.Text))
        {
            if (!TryNormalizeMessageText(request.Text, out normalizedText, out var textError))
            {
                return BadRequest(textError);
            }
        }

        if (!TryValidateImageUpload(request.File, out var fileError))
        {
            return BadRequest(fileError);
        }
        var file = request.File!;

        var message = new Message
        {
            SenderId = userId,
            Text = normalizedText
        };

        var uploadsRoot = Path.Combine(_environment.ContentRootPath, "uploads");
        var tempRoot = Path.Combine(_environment.ContentRootPath, "uploads_tmp");
        Directory.CreateDirectory(tempRoot);

        var safeFileName = Path.GetFileName(file.FileName);
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var messageFolder = Path.Combine(uploadsRoot, "messages", message.Id.ToString("N"));
        var finalPath = Path.Combine(messageFolder, storedFileName);
        var tempPath = Path.Combine(tempRoot, $"{Guid.NewGuid():N}{extension}");

        try
        {
            await using var stream = System.IO.File.Create(tempPath);
            await file.CopyToAsync(stream);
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
            ContentType = file.ContentType,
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

            var client = _httpClientFactory.CreateClient("StorageService");
            try
            {
                using var content = new MultipartFormDataContent();
                using var fileStream = System.IO.File.OpenRead(finalPath);
                using var streamContent = new StreamContent(fileStream);
                content.Add(streamContent, "file", storedFileName);
                await client.PostAsync($"/api/storage/upload?folder=uploads&subfolder=messages/{message.Id:N}&preserveFileName=true", content);
            }
            catch { /* best effort */ }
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

        var trimmedQuery = query?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(trimmedQuery))
        {
            return BadRequest("Query is required.");
        }

        if (trimmedQuery.Length > MaxSearchQueryLength)
        {
            return BadRequest($"Query is too long. Max {MaxSearchQueryLength} characters.");
        }

        var tokens = trimmedQuery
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
    [RequestSizeLimit(MaxAttachmentRequestBytes)]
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

        if (!TryValidateImageUpload(request.File, out var fileError))
        {
            return BadRequest(fileError);
        }
        var file = request.File!;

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

        var safeFileName = Path.GetFileName(file.FileName);
        var extension = Path.GetExtension(safeFileName);
        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var messageFolder = Path.Combine(uploadsRoot, "messages", messageId.ToString("N"));
        var finalPath = Path.Combine(messageFolder, storedFileName);
        var tempPath = Path.Combine(tempRoot, $"{Guid.NewGuid():N}{extension}");

        try
        {
            await using var stream = System.IO.File.Create(tempPath);
            await file.CopyToAsync(stream);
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
            ContentType = file.ContentType,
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

            var client = _httpClientFactory.CreateClient("StorageService");
            try
            {
                using var content = new MultipartFormDataContent();
                using var fileStream = System.IO.File.OpenRead(finalPath);
                using var streamContent = new StreamContent(fileStream);
                content.Add(streamContent, "file", storedFileName);
                await client.PostAsync($"/api/storage/upload?folder=uploads&subfolder=messages/{messageId:N}&preserveFileName=true", content);
            }
            catch { /* best effort */ }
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

    private static bool TryNormalizeMessageText(string? text, out string normalized, out string error)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(text))
        {
            error = "Text is required.";
            return false;
        }

        normalized = text.Trim();
        if (normalized.Length > MaxMessageTextLength)
        {
            error = $"Text is too long. Max {MaxMessageTextLength} characters.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool TryValidateImageUpload(IFormFile? file, out string error)
    {
        if (file == null || file.Length == 0)
        {
            error = "File is required.";
            return false;
        }

        if (file.Length > MaxAttachmentBytes)
        {
            error = $"File is too large. Max {MaxAttachmentBytes / (1024 * 1024)} MB.";
            return false;
        }

        var extension = Path.GetExtension(file.FileName);
        if (string.IsNullOrWhiteSpace(extension) || !AllowedImageExtensions.Contains(extension))
        {
            error = "Only image files are allowed.";
            return false;
        }

        if (string.IsNullOrWhiteSpace(file.ContentType) || !AllowedImageContentTypes.Contains(file.ContentType))
        {
            error = "Only image files are allowed.";
            return false;
        }

        if (!HasValidImageSignature(file, extension))
        {
            error = "Invalid image file.";
            return false;
        }

        error = string.Empty;
        return true;
    }

    private static bool HasValidImageSignature(IFormFile file, string extension)
    {
        Span<byte> header = stackalloc byte[12];
        using var stream = file.OpenReadStream();
        var read = stream.Read(header);
        if (read < header.Length)
        {
            return false;
        }

        if (extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
            extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0xFF && header[1] == 0xD8;
        }

        if (extension.Equals(".png", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0x89 &&
                   header[1] == 0x50 &&
                   header[2] == 0x4E &&
                   header[3] == 0x47 &&
                   header[4] == 0x0D &&
                   header[5] == 0x0A &&
                   header[6] == 0x1A &&
                   header[7] == 0x0A;
        }

        if (extension.Equals(".gif", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0x47 &&
                   header[1] == 0x49 &&
                   header[2] == 0x46 &&
                   header[3] == 0x38 &&
                   (header[4] == 0x37 || header[4] == 0x39) &&
                   header[5] == 0x61;
        }

        if (extension.Equals(".webp", StringComparison.OrdinalIgnoreCase))
        {
            return header[0] == 0x52 &&
                   header[1] == 0x49 &&
                   header[2] == 0x46 &&
                   header[3] == 0x46 &&
                   header[8] == 0x57 &&
                   header[9] == 0x45 &&
                   header[10] == 0x42 &&
                   header[11] == 0x50;
        }

        return false;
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
        public string? Text { get; set; }
        public IFormFile? File { get; set; }
    }
    public class AddAttachmentRequest
    {
        public IFormFile? File { get; set; }
    }
    public record InternalNotificationRequest(string UserId, string Type, string? PayloadJson);
    public record BlockCheckResponse(bool Blocked);
}
