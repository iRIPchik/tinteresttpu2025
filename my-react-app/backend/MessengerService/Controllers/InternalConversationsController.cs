using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using MessengerService.Data;
using MessengerService.Models;
using MessengerService.Helpers;
using MessengerService.Services;

namespace MessengerService.Controllers;

[ApiController]
[Route("api/internal/conversations")]
public class InternalConversationsController : ControllerBase
{
    private const string InternalApiKeyHeader = "X-Internal-Api-Key";
    private readonly MessengerDbContext _db;
    private readonly IConfiguration _configuration;
    private readonly ILogger<InternalConversationsController> _logger;

    public InternalConversationsController(
        MessengerDbContext db,
        IConfiguration configuration,
        ILogger<InternalConversationsController> logger)
    {
        _db = db;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("create")]
    [EnableRateLimiting(MessengerRateLimitingConfiguration.InternalPolicy)]
    public async Task<IActionResult> CreateConversation([FromBody] CreateConversationRequest request)
    {
        if (!IsInternalRequestAuthorized())
        {
            return Unauthorized("Invalid internal API key");
        }

        if (string.IsNullOrWhiteSpace(request.UserId1) || string.IsNullOrWhiteSpace(request.UserId2))
        {
            return BadRequest("Both user IDs are required");
        }

        if (request.UserId1 == request.UserId2)
        {
            return BadRequest("Cannot create conversation with self");
        }

        var directKey = DirectConversationKey.Build(request.UserId1, request.UserId2);
        
        var existingConversation = await _db.Conversations
            .FirstOrDefaultAsync(c => c.DirectKey == directKey);

        if (existingConversation != null)
        {
            return Ok(new { conversationId = existingConversation.Id, created = false });
        }

        var conversation = new Conversation
        {
            DirectKey = directKey,
            CreatedAt = DateTime.UtcNow
        };

        conversation.Members.Add(new ConversationMember { UserId = request.UserId1 });
        conversation.Members.Add(new ConversationMember { UserId = request.UserId2 });

        try
        {
            _db.Conversations.Add(conversation);
            await _db.SaveChangesAsync();
            return Ok(new { conversationId = conversation.Id, created = true });
        }
        catch (DbUpdateException)
        {
            // Handle race condition
            _db.ChangeTracker.Clear();
            existingConversation = await _db.Conversations
                .FirstOrDefaultAsync(c => c.DirectKey == directKey);

            if (existingConversation != null)
            {
                return Ok(new { conversationId = existingConversation.Id, created = false });
            }
            
            throw;
        }
    }

    private bool IsInternalRequestAuthorized()
    {
        var apiKey = _configuration["InternalAuth:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            _logger.LogWarning("InternalAuth:ApiKey is not configured.");
            return false;
        }

        if (!Request.Headers.TryGetValue(InternalApiKeyHeader, out var providedKey))
        {
            return false;
        }

        return string.Equals(providedKey.ToString(), apiKey, StringComparison.Ordinal);
    }

    public record CreateConversationRequest(string UserId1, string UserId2);
}
