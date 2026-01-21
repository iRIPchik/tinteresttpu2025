using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;

namespace TInterestAPI.Services;

public class ProfileViewCleanupService : BackgroundService
{
    private readonly IServiceProvider _provider;

    public ProfileViewCleanupService(IServiceProvider provider)
    {
        _provider = provider;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _provider.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                var cutoff = DateTime.UtcNow.AddDays(-30);

                db.Database.SetCommandTimeout(120);
                await db.ProfileViews
                    .Where(v => v.ViewedAt < cutoff)
                    .ExecuteDeleteAsync(stoppingToken);
            }
            catch (Exception ex)
            {
                // Можно логировать
                Console.WriteLine($"Error cleaning ProfileViews: {ex}");
            }

            // Ждем 24 часа
            await Task.Delay(TimeSpan.FromHours(24), stoppingToken);
        }
    }
}
