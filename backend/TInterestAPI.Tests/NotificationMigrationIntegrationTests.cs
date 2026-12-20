using Microsoft.EntityFrameworkCore;
using NotificationService.Data;
using NotificationService.Models;
using Testcontainers.PostgreSql;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class NotificationMigrationIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
    }

    public async Task DisposeAsync() => await _postgres.DisposeAsync();

    [Fact]
    public async Task MigrationCreatesIdempotencyColumnAndUniqueIndex()
    {
        await using var db = new NotificationDbContext(
            new DbContextOptionsBuilder<NotificationDbContext>()
                .UseNpgsql(_postgres.GetConnectionString())
                .Options);

        await db.Database.MigrateAsync();
        db.Notifications.Add(new Notification
        {
            UserId = "user-1",
            Type = "message_received",
            SourceKey = "message:one:user-1"
        });
        await db.SaveChangesAsync();

        db.Notifications.Add(new Notification
        {
            UserId = "user-1",
            Type = "message_received",
            SourceKey = "message:one:user-1"
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }
}
