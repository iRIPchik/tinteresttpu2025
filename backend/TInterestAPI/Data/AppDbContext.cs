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
    public DbSet<UserBlock> UserBlocks => Set<UserBlock>();
    public DbSet<Friendship> Friendships => Set<Friendship>();
    public DbSet<ProfileView> ProfileViews => Set<ProfileView>();
    public DbSet<UserAvatar> UserAvatars => Set<UserAvatar>();
    public DbSet<CandidateRankRow> CandidateRankRows => Set<CandidateRankRow>();
    public DbSet<SimulationEvent> SimulationEvents => Set<SimulationEvent>();
    public DbSet<Cluster> Clusters => Set<Cluster>();
    public DbSet<UserCluster> UserClusters => Set<UserCluster>();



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
        // OnboardingAnswer — List<int>
        // ──────────────────────────────────────────────────────────────
        builder.Entity<OnboardingAnswer>(entity =>
        {
            entity.HasKey(a => a.Id);

            entity.Property(a => a.UserId).IsRequired();
            entity.Property(a => a.QuestionId).IsRequired();

            // 1 пользователь = 1 ответ на вопрос (обновляем при редактировании)
            entity.HasIndex(a => new { a.UserId, a.QuestionId })
                  .IsUnique();

            entity.HasIndex(a => a.UserId);

            // integer[] вместо jsonb (быстрее, проще, без сериализации)
            entity.Property(a => a.SelectedOptionIds)
                  .HasColumnType("integer[]")
                  .IsRequired();

            entity.Property(a => a.AnsweredAt)
                  .IsRequired();

            entity.HasOne(a => a.User)
                  .WithMany(u => u.OnboardingAnswers)
                  .HasForeignKey(a => a.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(a => a.SelectedOptionIds)
      .HasMethod("gin");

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

            entity.Property(l => l.IsDislike)
                  .HasDefaultValue(false);
        });

        builder.Entity<UserBlock>(entity =>
        {
            entity.HasOne(b => b.Blocker)
                  .WithMany()
                  .HasForeignKey(b => b.BlockerId)
                  .OnDelete(DeleteBehavior.NoAction);

            entity.HasOne(b => b.Blocked)
                  .WithMany()
                  .HasForeignKey(b => b.BlockedId)
                  .OnDelete(DeleteBehavior.NoAction);

            entity.HasIndex(b => new { b.BlockerId, b.BlockedId })
                  .IsUnique();

            entity.HasIndex(b => b.BlockerId);
            entity.HasIndex(b => b.BlockedId);
        });

        builder.Entity<Friendship>(entity =>
        {
            entity.HasIndex(f => f.PairKey).IsUnique();
            entity.HasIndex(f => f.UserId1);
            entity.HasIndex(f => f.UserId2);
        });

        builder.Entity<ProfileView>()
    .HasIndex(v => new { v.ViewerId, v.ViewedAt, v.ViewedId });
        builder.Entity<ProfileView>()
    .HasIndex(v => v.ViewedAt);



        builder.Entity<UserAvatar>(entity =>
        {
            entity.HasKey(a => a.Id);

            entity.HasIndex(a => new { a.UserId, a.CreatedAt });

            entity.Property(a => a.FocalPointX)
                  .HasDefaultValue(0.5d);

            entity.Property(a => a.FocalPointY)
                  .HasDefaultValue(0.22d);

            entity.ToTable(t =>
            {
                t.HasCheckConstraint("CK_UserAvatars_FocalPointX_Range", "\"FocalPointX\" >= 0 AND \"FocalPointX\" <= 1");
                t.HasCheckConstraint("CK_UserAvatars_FocalPointY_Range", "\"FocalPointY\" >= 0 AND \"FocalPointY\" <= 1");
            });

            entity.HasOne(a => a.User)
                  .WithMany()
                  .HasForeignKey(a => a.UserId)
                  .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SimulationEvent>(entity =>
        {
            entity.HasKey(e => e.EventId);

            entity.Property(e => e.AgentId)
                .HasMaxLength(128)
                .IsRequired();
            entity.Property(e => e.EventType)
                .HasMaxLength(32)
                .IsRequired();
            entity.Property(e => e.PolicyVersion)
                .HasMaxLength(64)
                .IsRequired();
            entity.Property(e => e.OccurredAt)
                .HasColumnType("timestamp with time zone")
                .IsRequired();
            entity.Property(e => e.Synthetic)
                .HasDefaultValue(true)
                .IsRequired();
            entity.Property(e => e.ClusterRankJson)
                .HasColumnType("jsonb");

            entity.Property(e => e.CandidateId).HasMaxLength(450);
            entity.Property(e => e.ImpressionEventId);
            entity.Property(e => e.CausationEventId);
            entity.Property(e => e.ConversationId);
            entity.Property(e => e.MessageId);
            entity.Property(e => e.AgentSnapshotId).HasMaxLength(128);
            entity.Property(e => e.CandidateSnapshotId).HasMaxLength(128);
            entity.Property(e => e.ModelId).HasMaxLength(128);
            entity.Property(e => e.PromptVersion).HasMaxLength(64);
            entity.Property(e => e.Source).HasMaxLength(64);
            entity.Property(e => e.CandidateSetId).HasMaxLength(128);
            entity.Property(e => e.MatchSessionId).HasMaxLength(128);
            entity.Property(e => e.DecisionReason).HasMaxLength(128);
            entity.Property(e => e.Operation).HasMaxLength(128);
            entity.Property(e => e.ErrorCode).HasMaxLength(128);

            entity.HasIndex(e => new { e.RunId, e.OccurredAt });
            entity.HasIndex(e => new { e.AgentId, e.OccurredAt });
            entity.HasIndex(e => new { e.EventType, e.OccurredAt });
        });

        builder.Entity<CandidateRankRow>(eb =>
        {
            eb.HasNoKey();
            eb.ToView(null); // говорит EF: это не таблица/не view
        });

        builder.Entity<CandidateRankRowWithKeys>(eb =>
        {
            eb.HasNoKey();
            eb.ToView(null);
        });

        // ──────────────────────────────────────────────────────────────
        // Clusters (справочник)
        // ──────────────────────────────────────────────────────────────
        builder.Entity<Cluster>(entity =>
        {
            entity.HasKey(c => c.Id);

            entity.Property(c => c.Code).IsRequired();
            entity.HasIndex(c => c.Code).IsUnique();

            entity.Property(c => c.Name).IsRequired();
            entity.Property(c => c.Family).IsRequired();

            entity.HasIndex(c => c.Family);
        });

        // ──────────────────────────────────────────────────────────────
        // UserClusters (результат кластеризации)
        // ──────────────────────────────────────────────────────────────
        builder.Entity<UserCluster>(entity =>
        {
            // Композитный PK (UserId, ClusterId)
            entity.HasKey(uc => new { uc.UserId, uc.ClusterId });

            entity.Property(uc => uc.Score).IsRequired();
            entity.Property(uc => uc.IsPrimary).IsRequired();
            entity.Property(uc => uc.UpdatedAt).IsRequired();

            entity.HasOne(uc => uc.User)
                  .WithMany() // можно сделать WithMany(u => u.UserClusters) если добавишь нав.свойство
                  .HasForeignKey(uc => uc.UserId)
                  .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(uc => uc.Cluster)
                  .WithMany()
                  .HasForeignKey(uc => uc.ClusterId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Для быстрого pre-filter по кластеру + сортировка по score
            entity.HasIndex(uc => new { uc.ClusterId, uc.Score });

            // Для частых выборок кластеров пользователя
            entity.HasIndex(uc => uc.UserId);
            entity.HasIndex(uc => new { uc.ClusterId, uc.UserId });

        });

        builder.Entity<Cluster>().HasData(
    // ---------- Leisure (D01–D14) ----------
    new Cluster { Id = 1, Code = "D01", Name = "Активный outdoor", Family = "Leisure" },
    new Cluster { Id = 2, Code = "D02", Name = "Активный социальный", Family = "Leisure" },
    new Cluster { Id = 3, Code = "D03", Name = "Домашний спокойный", Family = "Leisure" },
    new Cluster { Id = 4, Code = "D04", Name = "Домашний интеллектуальный", Family = "Leisure" },
    new Cluster { Id = 5, Code = "D05", Name = "Ивенты и впечатления", Family = "Leisure" },
    new Cluster { Id = 6, Code = "D06", Name = "Культурный досуг", Family = "Leisure" },
    new Cluster { Id = 7, Code = "D07", Name = "Путешествия — эмоции", Family = "Leisure" },
    new Cluster { Id = 8, Code = "D08", Name = "Путешествия — исследование", Family = "Leisure" },
    new Cluster { Id = 9, Code = "D09", Name = "Социальный досуг", Family = "Leisure" },
    new Cluster { Id = 10, Code = "D10", Name = "Гейминг", Family = "Leisure" },
    new Cluster { Id = 11, Code = "D11", Name = "Гастро-лайфстайл", Family = "Leisure" },
    new Cluster { Id = 12, Code = "D12", Name = "Музыкальный", Family = "Leisure" },
    new Cluster { Id = 13, Code = "D13", Name = "Смешанный актив", Family = "Leisure" },
    new Cluster { Id = 14, Code = "D14", Name = "Гибкий досуг", Family = "Leisure" },

    // ---------- Communication (C01–C09) ----------
    new Cluster { Id = 15, Code = "C01", Name = "Глубокое 1-на-1", Family = "Communication" },
    new Cluster { Id = 16, Code = "C02", Name = "Дружеское лёгкое", Family = "Communication" },
    new Cluster { Id = 17, Code = "C03", Name = "Лёгкий флирт", Family = "Communication" },
    new Cluster { Id = 18, Code = "C04", Name = "Партнёрский настрой", Family = "Communication" },
    new Cluster { Id = 19, Code = "C05", Name = "Онлайн-комфорт", Family = "Communication" },
    new Cluster { Id = 20, Code = "C06", Name = "Сразу оффлайн", Family = "Communication" },
    new Cluster { Id = 21, Code = "C07", Name = "Через совместные занятия", Family = "Communication" },
    new Cluster { Id = 22, Code = "C08", Name = "Групповая динамика", Family = "Communication" },
    new Cluster { Id = 23, Code = "C09", Name = "Гибкий формат общения", Family = "Communication" },

    // ---------- Topics (T01–T08) ----------
    new Cluster { Id = 24, Code = "T01", Name = "Культура и искусство", Family = "Topics" },
    new Cluster { Id = 25, Code = "T02", Name = "Наука и технологии", Family = "Topics" },
    new Cluster { Id = 26, Code = "T03", Name = "Саморазвитие и психология", Family = "Topics" },
    new Cluster { Id = 27, Code = "T04", Name = "Природа и животные", Family = "Topics" },
    new Cluster { Id = 28, Code = "T05", Name = "Спорт и здоровье", Family = "Topics" },
    new Cluster { Id = 29, Code = "T06", Name = "Кино и музыка", Family = "Topics" },
    new Cluster { Id = 30, Code = "T07", Name = "Гуманитарный микс", Family = "Topics" },
    new Cluster { Id = 31, Code = "T08", Name = "Рациональный микс", Family = "Topics" },

    // ---------- Values (V01–V09) ----------
    new Cluster { Id = 32, Code = "V01", Name = "Саморазвитие", Family = "Values" },
    new Cluster { Id = 33, Code = "V02", Name = "Семья и друзья", Family = "Values" },
    new Cluster { Id = 34, Code = "V03", Name = "Творчество", Family = "Values" },
    new Cluster { Id = 35, Code = "V04", Name = "Помощь другим", Family = "Values" },
    new Cluster { Id = 36, Code = "V05", Name = "Успех и признание", Family = "Values" },
    new Cluster { Id = 37, Code = "V06", Name = "Баланс жизни", Family = "Values" },
    new Cluster { Id = 38, Code = "V07", Name = "Самореализация", Family = "Values" },
    new Cluster { Id = 39, Code = "V08", Name = "Социальная значимость", Family = "Values" },
    new Cluster { Id = 40, Code = "V09", Name = "Гибкие ценности", Family = "Values" },

    // ---------- Rhythm (R01–R08) ----------
    new Cluster { Id = 41, Code = "R01", Name = "Жаворонок", Family = "Rhythm" },
    new Cluster { Id = 42, Code = "R02", Name = "Ночной", Family = "Rhythm" },
    new Cluster { Id = 43, Code = "R03", Name = "Планировщик", Family = "Rhythm" },
    new Cluster { Id = 44, Code = "R04", Name = "Спонтанный", Family = "Rhythm" },
    new Cluster { Id = 45, Code = "R05", Name = "Постоянное обучение", Family = "Rhythm" },
    new Cluster { Id = 46, Code = "R06", Name = "Баланс и отдых", Family = "Rhythm" },
    new Cluster { Id = 47, Code = "R07", Name = "Спорт-режим", Family = "Rhythm" },
    new Cluster { Id = 48, Code = "R08", Name = "Гибкий ритм", Family = "Rhythm" }
);


    }
}
