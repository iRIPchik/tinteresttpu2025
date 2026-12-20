using Microsoft.EntityFrameworkCore;
using MessengerService.Models;

namespace MessengerService.Data;

public class MessengerDbContext : DbContext
{
    public MessengerDbContext(DbContextOptions<MessengerDbContext> options)
        : base(options)
    {
    }

    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationMember> ConversationMembers => Set<ConversationMember>();
    public DbSet<Message> Messages => Set<Message>();
    public DbSet<MessageAttachment> MessageAttachments => Set<MessageAttachment>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Индексы против дублей участников и для ускорения выборки сообщений.
        modelBuilder.Entity<ConversationMember>()
            .HasIndex(m => new { m.ConversationId, m.UserId })
            .IsUnique();

        modelBuilder.Entity<Conversation>()
            .HasIndex(c => c.DirectKey)
            .IsUnique()
            .HasFilter("\"DirectKey\" IS NOT NULL");

        modelBuilder.Entity<Message>()
            .HasIndex(m => new { m.SenderId, m.ClientOperationId })
            .IsUnique();

        modelBuilder.Entity<Message>()
            .HasIndex(m => new { m.ConversationId, m.CreatedAt });

        modelBuilder.Entity<MessageAttachment>()
            .HasOne(a => a.Message)
            .WithMany(m => m.Attachments)
            .HasForeignKey(a => a.MessageId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<MessageAttachment>()
            .HasIndex(a => new { a.MessageId, a.CreatedAt });

        modelBuilder.Entity<OutboxMessage>()
            .HasIndex(e => e.IdempotencyKey)
            .IsUnique();

        modelBuilder.Entity<OutboxMessage>()
            .HasIndex(e => new { e.ProcessedAt, e.AvailableAt, e.LockedUntil });


    }
}
