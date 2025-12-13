// Data/AppDbContext.cs
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.ValueGeneration;
using System.Text.Json;
using TInterestAPI.Data;

namespace TInterestAPI.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // ──────────────────────────────────────────────────────────────
    // Таблицы приложения
    // ──────────────────────────────────────────────────────────────
    public DbSet<OnboardingAnswer> OnboardingAnswers => Set<OnboardingAnswer>();
    public DbSet<Like> Likes => Set<Like>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<ProfileView> ProfileViews => Set<ProfileView>();
    public DbSet<UserAvatar> UserAvatars => Set<UserAvatar>();

    // ──────────────────────────────────────────────────────────────
    // Fluent API — конфигурация моделей
    // ──────────────────────────────────────────────────────────────
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        // ──────────────────────────────────────────────────────────────
        // Пользователь (ApplicationUser)
        // ──────────────────────────────────────────────────────────────
        builder.Entity<ApplicationUser>(entity =>
        {
            entity.HasIndex(u => u.Nickname)
                  .IsUnique()
                  .HasFilter("\"Nickname\" IS NOT NULL"); // Для PostgreSQL

            // Все string поля без длины — text (по умолчанию в Postgres)
        });

        // ──────────────────────────────────────────────────────────────
        // OnboardingAnswer — List<int> → jsonb
        // ──────────────────────────────────────────────────────────────
        builder.Entity<OnboardingAnswer>(entity =>
        {
            entity.HasKey(a => a.Id);

            entity.Property(a => a.SelectedOptionIds)
                  .HasColumnType("jsonb")
                  .HasConversion(
                      v => JsonSerializer.Serialize(v, (JsonSerializerOptions)null),
                      v => JsonSerializer.Deserialize<List<int>>(v, (JsonSerializerOptions)null) ?? new List<int>(),
                      new ValueComparer<List<int>>(
                          (c1, c2) => c1!.SequenceEqual(c2!),
                          c => c.Aggregate(0, (a, v) => HashCode.Combine(a, v.GetHashCode())),
                          c => c.ToList()));

            entity.Property(a => a.AnsweredAt)
                  .IsRequired();
        });

        // ──────────────────────────────────────────────────────────────
        // Like (лайки) — без каскадного удаления (избегаем циклов в Postgres)
        // ──────────────────────────────────────────────────────────────
        builder.Entity<Like>(entity =>
        {
            entity.HasOne(l => l.FromUser)
                  .WithMany()
                  .HasForeignKey(l => l.FromUserId)
                  .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(l => l.ToUser)
                  .WithMany()
                  .HasForeignKey(l => l.ToUserId)
                  .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(l => new { l.FromUserId, l.ToUserId })
                  .IsUnique();
        });

        builder.Entity<Friendship>(entity =>
        {
            entity.HasIndex(f => f.PairKey).IsUnique();
        });

        builder.Entity<ProfileView>()
        .HasIndex(v => v.ViewerId);
        builder.Entity<ProfileView>()
            .HasIndex(v => new { v.ViewerId, v.ViewedAt });

        builder.Entity<UserAvatar>(entity =>
        {
            entity.HasKey(a => a.Id);

            entity.HasIndex(a => new { a.UserId, a.CreatedAt });

            entity.HasOne(a => a.User)
                  .WithMany()
                  .HasForeignKey(a => a.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

    }
}