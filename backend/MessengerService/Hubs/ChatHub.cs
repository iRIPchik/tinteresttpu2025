using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using MessengerService.Data;
using MessengerService.Services;

namespace MessengerService.Hubs;

// SignalR-хаб для сообщений в реальном времени.
[Authorize]
public class ChatHub : Hub
{
    private readonly MessengerDbContext _db;

    public override async Task OnConnectedAsync()
    {
        MessengerMetrics.ActiveSignalRConnections.Inc();
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        MessengerMetrics.ActiveSignalRConnections.Dec();
        await base.OnDisconnectedAsync(exception);
    }

    public ChatHub(MessengerDbContext db)
    {
        _db = db;
    }

    public async Task JoinConversation(string conversationId)
    {
        // В группу могут входить только участники диалога.
        var userId = Context.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            return;
        }

        if (!Guid.TryParse(conversationId, out var parsedId))
        {
            return;
        }

        var isMember = await _db.ConversationMembers
            .AnyAsync(m => m.ConversationId == parsedId && m.UserId == userId);

        if (!isMember)
        {
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, conversationId);
    }

    public async Task LeaveConversation(string conversationId)
    {
        // Клиент может выйти из группы диалога.
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, conversationId);
    }
}
