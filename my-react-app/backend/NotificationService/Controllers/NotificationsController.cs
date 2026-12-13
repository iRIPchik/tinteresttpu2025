using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using NotificationService.Data;
using NotificationService.Hubs;
using NotificationService.Models;
using NotificationService.Services;

namespace NotificationService.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
// Уведомления текущего пользователя + внутренний endpoint для сервисов.
public class NotificationsController : ControllerBase
{
    private const string InternalApiKeyHeader = "X-Internal-Api-Key";
    private static readonly string[] SympathyNotificationTypes = ["like_changed", "mutual_like"];
    private readonly NotificationDbContext _db;
    private readonly IHubContext<NotificationHub> _hub;
    private readonly string? _internalApiKey;

    public NotificationsController(NotificationDbContext db, IHubContext<NotificationHub> hub, IConfiguration configuration)
    {
        _db = db;
        _hub = hub;
        _internalApiKey = configuration["InternalAuth:ApiKey"];
    }

    [HttpGet]
    public async Task<ActionResult<List<NotificationDto>>> GetNotifications(
        [FromQuery] int limit = 50,
        [FromQuery] DateTime? before = null)
    {
        // Возвращает уведомления для авторизованного пользователя.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        limit = Math.Clamp(limit, 1, 100);
        var query = _db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        if (before.HasValue)
            query = query.Where(n => n.CreatedAt < before.Value);

        var notifications = await query
            .OrderByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(limit)
            .Select(n => new NotificationDto(n.Id, n.Type, n.PayloadJson, n.CreatedAt))
            .ToListAsync();

        return Ok(notifications);
    }

    [HttpPost]
    public async Task<ActionResult<NotificationDto>> CreateNotification([FromBody] CreateNotificationRequest request)
    {
        // Пользователь может создавать уведомления только для себя.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var targetUserId = string.IsNullOrWhiteSpace(request.UserId) ? userId : request.UserId.Trim();
        if (!string.Equals(targetUserId, userId, StringComparison.Ordinal))
        {
            return Forbid();
        }

        if (string.IsNullOrWhiteSpace(request.Type))
        {
            return BadRequest("Type is required.");
        }

        var notification = new Notification
        {
            UserId = targetUserId,
            Type = request.Type.Trim(),
            PayloadJson = request.PayloadJson
        };

        _db.Notifications.Add(notification);
        await _db.SaveChangesAsync();

        var dto = new NotificationDto(notification.Id, notification.Type, notification.PayloadJson, notification.CreatedAt);

        await _hub.Clients.User(targetUserId).SendAsync("notification", dto);

        return Ok(dto);
    }

    [HttpPost("internal")]
    [AllowAnonymous]
    [EnableRateLimiting(NotificationRateLimitingConfiguration.InternalPolicy)]
    public async Task<ActionResult<NotificationDto>> CreateNotificationInternal([FromBody] CreateNotificationRequest request)
    {
        // Endpoint для сервисов, защищенный статическим API-ключом.
        if (!IsInternalRequestAuthorized())
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(request.UserId))
        {
            return BadRequest("UserId is required.");
        }

        if (string.IsNullOrWhiteSpace(request.Type))
        {
            return BadRequest("Type is required.");
        }

        var targetUserId = request.UserId.Trim();
        if (!string.IsNullOrWhiteSpace(request.IdempotencyKey))
        {
            var existing = await _db.Notifications
                .AsNoTracking()
                .FirstOrDefaultAsync(n => n.SourceKey == request.IdempotencyKey);
            if (existing != null)
                return Ok(new NotificationDto(existing.Id, existing.Type, existing.PayloadJson, existing.CreatedAt));
        }

        var notification = new Notification
        {
            UserId = targetUserId,
            Type = request.Type.Trim(),
            PayloadJson = request.PayloadJson,
            SourceKey = request.IdempotencyKey
        };

        _db.Notifications.Add(notification);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            !string.IsNullOrWhiteSpace(request.IdempotencyKey) &&
            IsUniqueViolation(ex))
        {
            // Two workers may pass the initial read before one inserts the
            // source key. The unique constraint is the final idempotency gate.
            _db.ChangeTracker.Clear();
            var existing = await _db.Notifications
                .AsNoTracking()
                .FirstOrDefaultAsync(n => n.SourceKey == request.IdempotencyKey);
            if (existing == null)
                throw;

            return Ok(new NotificationDto(
                existing.Id,
                existing.Type,
                existing.PayloadJson,
                existing.CreatedAt));
        }

        var dto = new NotificationDto(notification.Id, notification.Type, notification.PayloadJson, notification.CreatedAt);

        await _hub.Clients.User(targetUserId).SendAsync("notification", dto);

        return Ok(dto);
    }

    [HttpPost("{id:guid}/read")]
    public async Task<IActionResult> MarkRead(Guid id)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        var notification = await _db.Notifications.FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);
        if (notification == null)
        {
            return NotFound();
        }

        // Удаляем уведомление сразу после чтения.
        _db.Notifications.Remove(notification);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead()
    {
        // Удаляет все уведомления текущего пользователя.
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        await _db.Notifications
            .Where(n => n.UserId == userId)
            .ExecuteDeleteAsync();

        return NoContent();
    }

    [HttpPost("read-sympathies")]
    public async Task<IActionResult> MarkSympathiesRead()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return Unauthorized();
        }

        await _db.Notifications
            .Where(n => n.UserId == userId && SympathyNotificationTypes.Contains(n.Type))
            .ExecuteDeleteAsync();

        return NoContent();
    }

    private bool IsInternalRequestAuthorized()
    {
        // Проверяет заголовок X-Internal-Api-Key по конфигурации.
        if (string.IsNullOrWhiteSpace(_internalApiKey))
        {
            return false;
        }

        if (!Request.Headers.TryGetValue(InternalApiKeyHeader, out var providedKey))
        {
            return false;
        }

        return string.Equals(providedKey.ToString(), _internalApiKey, StringComparison.Ordinal);
    }

    private static bool IsUniqueViolation(DbUpdateException exception)
        => exception.InnerException is PostgresException { SqlState: "23505" };

    public record CreateNotificationRequest(string? UserId, string Type, string? PayloadJson, string? IdempotencyKey = null);
    public record NotificationDto(Guid Id, string Type, string? PayloadJson, DateTime CreatedAt);
}
