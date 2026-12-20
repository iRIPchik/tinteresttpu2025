using Microsoft.EntityFrameworkCore;
using MessengerService.Data;
using MessengerService.Models;
using NotificationService.Data;
using NotificationService.Models;
using Testcontainers.PostgreSql;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class RetentionCleanupIntegrationTests : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();
    private readonly string _uploadsRoot = Path.Combine(
        Path.GetTempPath(),
        $"tinterest-retention-{Guid.NewGuid():N}");

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        Directory.CreateDirectory(_uploadsRoot);
    }

    public async Task DisposeAsync()
    {
        if (Directory.Exists(_uploadsRoot))
            Directory.Delete(_uploadsRoot, recursive: true);
        await _postgres.DisposeAsync();
    }

    [Fact]
    public async Task NotificationCleanup_DeletesOldRowsInBoundedBatches()
    {
        await using var db = CreateNotificationDb();
        await db.Database.MigrateAsync();

        var cutoff = DateTime.UtcNow.AddDays(-30);
        db.Notifications.AddRange(
            new Notification { UserId = "old-1", Type = "old", CreatedAt = cutoff.AddMinutes(-2) },
            new Notification { UserId = "old-2", Type = "old", CreatedAt = cutoff.AddMinutes(-1) },
            new Notification { UserId = "new", Type = "new", CreatedAt = cutoff.AddMinutes(1) });
        await db.SaveChangesAsync();

        var deleted = await NotificationService.Services.NotificationCleanupService
            .DeleteExpiredAsync(db, cutoff, batchSize: 1, CancellationToken.None);

        Assert.Equal(2, deleted);
        Assert.Equal(["new"], await db.Notifications
            .OrderBy(notification => notification.UserId)
            .Select(notification => notification.UserId)
            .ToListAsync());
    }

    [Fact]
    public async Task OutboxCleanup_DeletesOnlyProcessedRowsPastRetention()
    {
        await using var db = CreateMessengerDb();
        await db.Database.MigrateAsync();

        var cutoff = DateTime.UtcNow.AddDays(-30);
        db.OutboxMessages.AddRange(
            new OutboxMessage
            {
                EventType = "notification",
                IdempotencyKey = "processed-old",
                PayloadJson = "{}",
                OccurredAt = cutoff.AddDays(-2),
                ProcessedAt = cutoff.AddDays(-1)
            },
            new OutboxMessage
            {
                EventType = "notification",
                IdempotencyKey = "dead-old",
                PayloadJson = "{}",
                OccurredAt = cutoff.AddDays(-2),
                IsDeadLetter = true,
                AvailableAt = DateTime.MaxValue
            },
            new OutboxMessage
            {
                EventType = "notification",
                IdempotencyKey = "pending-old",
                PayloadJson = "{}",
                OccurredAt = cutoff.AddDays(-2),
                AvailableAt = cutoff.AddDays(-1)
            },
            new OutboxMessage
            {
                EventType = "notification",
                IdempotencyKey = "dead-new",
                PayloadJson = "{}",
                OccurredAt = cutoff.AddDays(1),
                IsDeadLetter = true,
                AvailableAt = DateTime.MaxValue
            });
        await db.SaveChangesAsync();

        var deleted = await MessengerService.Services.OutboxCleanupService
            .DeleteExpiredAsync(db, cutoff, batchSize: 1, CancellationToken.None);

        Assert.Equal(1, deleted);
        Assert.Equal(
            ["dead-new", "dead-old", "pending-old"],
            await db.OutboxMessages
                .OrderBy(message => message.IdempotencyKey)
                .Select(message => message.IdempotencyKey)
                .ToListAsync());
    }

    [Fact]
    public async Task AttachmentCleanup_DeletesOnlyOldFilesWithoutMetadata()
    {
        await using var db = CreateMessengerDb();
        await db.Database.MigrateAsync();

        var messageId = Guid.NewGuid();
        var messageFolder = Path.Combine(_uploadsRoot, "messages", messageId.ToString("N"));
        Directory.CreateDirectory(messageFolder);
        var referencedPath = Path.Combine(messageFolder, "kept.png");
        var orphanPath = Path.Combine(messageFolder, "orphan.png");
        var recentOrphanPath = Path.Combine(messageFolder, "recent.png");
        await File.WriteAllTextAsync(referencedPath, "kept");
        await File.WriteAllTextAsync(orphanPath, "orphan");
        await File.WriteAllTextAsync(recentOrphanPath, "recent");
        File.SetLastWriteTimeUtc(referencedPath, DateTime.UtcNow.AddDays(-2));
        File.SetLastWriteTimeUtc(orphanPath, DateTime.UtcNow.AddDays(-2));

        var conversationId = Guid.NewGuid();
        db.Messages.Add(new Message
        {
            Id = messageId,
            ConversationId = conversationId,
            SenderId = "user-1",
            Text = "message"
        });
        db.Conversations.Add(new Conversation
        {
            Id = conversationId,
            Members = [new ConversationMember { UserId = "user-1" }]
        });
        db.MessageAttachments.Add(new MessageAttachment
        {
            MessageId = messageId,
            RelativePath = $"messages/{messageId:N}/kept.png"
        });
        await db.SaveChangesAsync();

        var deleted = await MessengerService.Services.AttachmentCleanupService
            .DeleteOrphanFilesAsync(
                db,
                _uploadsRoot,
                DateTime.UtcNow.AddHours(-1),
                maxFiles: 10,
                CancellationToken.None);

        Assert.Equal(1, deleted);
        Assert.True(File.Exists(referencedPath));
        Assert.False(File.Exists(orphanPath));
        Assert.True(File.Exists(recentOrphanPath));
    }

    [Fact]
    public void TemporaryUploadCleanup_IsBoundedAndKeepsRecentFiles()
    {
        var root = Path.Combine(_uploadsRoot, "uploads_tmp");
        Directory.CreateDirectory(root);
        var oldOne = Path.Combine(root, "old-1.tmp");
        var oldTwo = Path.Combine(root, "old-2.tmp");
        var recent = Path.Combine(root, "recent.tmp");
        File.WriteAllText(oldOne, "old");
        File.WriteAllText(oldTwo, "old");
        File.WriteAllText(recent, "recent");
        File.SetLastWriteTimeUtc(oldOne, DateTime.UtcNow.AddHours(-2));
        File.SetLastWriteTimeUtc(oldTwo, DateTime.UtcNow.AddHours(-2));

        var deleted = MessengerService.Services.TempUploadsCleanupService
            .DeleteExpiredFiles(root, DateTime.UtcNow.AddHours(-1), maxFiles: 1);

        Assert.Equal(1, deleted);
        Assert.Equal(2, Directory.EnumerateFiles(root).Count());
        Assert.True(File.Exists(recent));
    }

    [Fact]
    public void TemporaryUploadCleanup_BoundsFilesystemEntriesScanned()
    {
        var root = Path.Combine(_uploadsRoot, "uploads_tmp", "nested");
        Directory.CreateDirectory(root);
        for (var index = 0; index < 4; index++)
        {
            var file = Path.Combine(root, $"old-{index}.tmp");
            File.WriteAllText(file, "old");
            File.SetLastWriteTimeUtc(file, DateTime.UtcNow.AddHours(-2));
        }

        var deleted = MessengerService.Services.TempUploadsCleanupService
            .DeleteExpiredFiles(
                Path.Combine(_uploadsRoot, "uploads_tmp"),
                DateTime.UtcNow.AddHours(-1),
                maxFiles: 10,
                maxEntries: 2);

        Assert.InRange(deleted, 0, 1);
        Assert.Equal(4 - deleted, Directory.EnumerateFiles(root).Count());
    }

    private NotificationDbContext CreateNotificationDb()
        => new(new DbContextOptionsBuilder<NotificationDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options);

    private MessengerDbContext CreateMessengerDb()
        => new(new DbContextOptionsBuilder<MessengerDbContext>()
            .UseNpgsql(_postgres.GetConnectionString())
            .Options);
}
