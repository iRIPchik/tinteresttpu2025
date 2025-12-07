using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Text.Json;
using TInterestAPI.Models;

namespace TInterestAPI.Data;

public class AppDbContext : IdentityDbContext<ApplicationUser>
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // ──────────────────────────────────────────────────────────────
    //   Таблицы приложения
    // ──────────────────────────────────────────────────────────────

    public DbSet<OnboardingAnswer> OnboardingAnswers => Set<OnboardingAnswer>();
    public DbSet<Like> Likes => Set<Like>();

    // ──────────────────────────────────────────────────────────────
    //   Fluent API — конфигурация моделей
    // ──────────────────────────────────────────────────────────────

    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity MUST go first
        base.OnModelCreating(builder);

        // ──────────────────────────────────────────────────────────────
        //   Пользователь (ApplicationUser)
        // ──────────────────────────────────────────────────────────────

        builder.Entity<ApplicationUser>()
            .HasIndex(u => u.Nickname)
            .IsUnique();

        // ──────────────────────────────────────────────────────────────
        //   OnboardingAnswer (JSONB для PostgreSQL)
        // ──────────────────────────────────────────────────────────────

        builder.Entity<OnboardingAnswer>(ConfigureOnboardingAnswer);

        // ──────────────────────────────────────────────────────────────
        //   Like (лайки)
        // ──────────────────────────────────────────────────────────────

        builder.Entity<Like>()
            .HasOne(l => l.FromUser)
            .WithMany()
            .HasForeignKey(l => l.FromUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Entity<Like>()
            .HasOne(l => l.ToUser)
            .WithMany()
            .HasForeignKey(l => l.ToUserId)
            .OnDelete(DeleteBehavior.NoAction);

        builder.Entity<Like>()
            .HasIndex(l => new { l.FromUserId, l.ToUserId })
            .IsUnique();
    }

    private void ConfigureOnboardingAnswer(EntityTypeBuilder<OnboardingAnswer> builder)
    {
        builder.HasKey(a => a.Id); // Явный PK
        builder.Property(a => a.SelectedOptionIdsJson)
               .HasColumnType("jsonb")
               .IsRequired();

        builder.Property(a => a.AnsweredAt)
               .IsRequired(); // Для SeedData
    }

}
