using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace NotificationService.Hubs;

// SignalR-хаб для пуша уведомлений подключенным пользователям.
[Authorize]
public class NotificationHub : Hub
{
}
