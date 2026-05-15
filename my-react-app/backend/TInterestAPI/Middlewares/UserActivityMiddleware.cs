using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

namespace TInterestAPI.Middlewares;

public class UserActivityMiddleware
{
    private readonly RequestDelegate _next;

    public UserActivityMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, AppDbContext db)
    {
        await _next(context);

        if (context.User?.Identity?.IsAuthenticated == true)
        {
            var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (!string.IsNullOrWhiteSpace(userId))
            {
                try
                {
                    var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId);
                    if (user != null)
                    {
                        // Обновляем активность не чаще чем раз в 1 минуту, чтобы не перегружать БД
                        if ((DateTime.UtcNow - user.LastSeenAt).TotalMinutes > 1)
                        {
                            user.LastSeenAt = DateTime.UtcNow;
                            await db.SaveChangesAsync();
                        }
                    }
                }
                catch
                {
                    // Логируем или игнорируем ошибку обновления активности (best effort)
                }
            }
        }
    }
}

public static class UserActivityMiddlewareExtensions
{
    public static IApplicationBuilder UseUserActivity(this IApplicationBuilder builder)
    {
        return builder.UseMiddleware<UserActivityMiddleware>();
    }
}
