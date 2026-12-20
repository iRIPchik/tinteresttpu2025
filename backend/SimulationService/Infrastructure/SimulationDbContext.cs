using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using System.Text.Json;
using SimulationService.Domain;

namespace SimulationService.Infrastructure;

public sealed class SimulationDbContext(DbContextOptions<SimulationDbContext> options)
    : DbContext(options)
{
    public DbSet<SimulationRun> Runs => Set<SimulationRun>();
    public DbSet<SimulationAgent> Agents => Set<SimulationAgent>();
    public DbSet<AgentCredential> AgentCredentials => Set<AgentCredential>();
    public DbSet<AgentState> AgentStates => Set<AgentState>();
    public DbSet<AgentMemory> AgentMemories => Set<AgentMemory>();
    public DbSet<ContactMemory> ContactMemories => Set<ContactMemory>();
    public DbSet<QueueEvent> QueueEvents => Set<QueueEvent>();
    public DbSet<SimulationEvent> Events => Set<SimulationEvent>();
    public DbSet<ApiCallLog> ApiCallLogs => Set<ApiCallLog>();
    public DbSet<DecisionSession> DecisionSessions => Set<DecisionSession>();
    public DbSet<ModelCall> ModelCalls => Set<ModelCall>();
    public DbSet<DecisionRound> DecisionRounds => Set<DecisionRound>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<SimulationRun>(entity =>
        {
            entity.ToTable("simulation_runs");
            entity.HasKey(x => x.RunId);
            entity.Property(x => x.Status).HasConversion(v => Snake(v.ToString()), v => ParseStatus<RunStatus>(v)).HasMaxLength(32);
            entity.Property(x => x.ManifestJson).HasColumnType("jsonb");
            entity.Property(x => x.CheckpointJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<SimulationAgent>(entity =>
        {
            entity.ToTable("simulation_agents");
            entity.HasKey(x => x.AgentId);
            entity.HasOne(x => x.Run).WithMany(x => x.Agents).HasForeignKey(x => x.RunId);
            entity.HasIndex(x => new { x.RunId, x.SiteUserId }).IsUnique();
            entity.Property(x => x.PersonaJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<AgentCredential>(entity =>
        {
            entity.ToTable("agent_credentials");
            entity.HasKey(x => x.AgentId);
            entity.HasOne(x => x.Agent).WithOne(x => x.Credential).HasForeignKey<AgentCredential>(x => x.AgentId);
        });

        modelBuilder.Entity<AgentState>(entity =>
        {
            entity.ToTable("agent_states");
            entity.HasKey(x => x.AgentId);
            entity.HasOne(x => x.Agent).WithOne(x => x.State).HasForeignKey<AgentState>(x => x.AgentId);
            entity.Property(x => x.StateJson).HasColumnType("jsonb");
            entity.Property(x => x.CoefficientsJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<AgentMemory>(entity =>
        {
            entity.ToTable("agent_memories");
            entity.HasKey(x => x.MemoryId);
            entity.HasIndex(x => new { x.AgentId, x.CreatedAtVirtual });
            entity.Property(x => x.ContentJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<ContactMemory>(entity =>
        {
            entity.ToTable("contact_memories");
            entity.HasKey(x => new { x.AgentId, x.ContactKey });
            entity.HasIndex(x => new { x.AgentId, x.SiteUserId }).IsUnique();
            entity.Property(x => x.RelationshipJson).HasColumnType("jsonb");
            entity.Property(x => x.SummaryJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<QueueEvent>(entity =>
        {
            entity.ToTable("queue_events");
            entity.HasKey(x => x.QueueEventId);
            entity.HasOne(x => x.Agent).WithMany(x => x.QueueEvents).HasForeignKey(x => x.AgentId);
            entity.HasIndex(x => new { x.Status, x.ScheduledAt });
            entity.HasIndex(x => new { x.AgentId, x.IdempotencyKey }).IsUnique();
            entity.Property(x => x.Status).HasConversion(v => Snake(v.ToString()), v => ParseStatus<QueueEventStatus>(v)).HasMaxLength(32);
            entity.Property(x => x.PayloadJson).HasColumnType("jsonb");
            entity.Property(x => x.LastErrorJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<SimulationEvent>(entity =>
        {
            entity.ToTable("simulation_events");
            entity.HasKey(x => x.EventId);
            entity.HasIndex(x => new { x.RunId, x.SequenceNo }).IsUnique();
            entity.HasIndex(x => new { x.AgentId, x.OccurredAtVirtual });
            entity.Property(x => x.PayloadJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<ApiCallLog>(entity =>
        {
            entity.ToTable("api_call_logs");
            entity.HasKey(x => x.ApiCallId);
            entity.HasIndex(x => new { x.EventId, x.AttemptNo }).IsUnique();
            entity.Property(x => x.DetailsJson).HasColumnType("jsonb");
        });

        modelBuilder.Entity<DecisionSession>(entity =>
        {
            entity.ToTable("decision_sessions", t =>
                t.HasCheckConstraint("ck_uncertainty", "uncertainty BETWEEN 0 AND 1"));
            entity.HasKey(x => x.SessionId);
            entity.HasIndex(x => x.QueueEventId).IsUnique();
            entity.HasIndex(x => new { x.AgentId, x.StartedAtVirtual });
            entity.HasOne<QueueEvent>().WithMany().HasForeignKey(x => x.QueueEventId);
            entity.HasOne<SimulationRun>().WithMany().HasForeignKey(x => x.RunId);
            entity.HasOne<SimulationAgent>().WithMany().HasForeignKey(x => new { x.RunId, x.AgentId })
                .HasPrincipalKey(x => new { x.RunId, x.AgentId });
            entity.HasOne<SimulationEvent>().WithMany().HasForeignKey(x => new { x.RunId, x.TriggerEventId })
                .HasPrincipalKey(x => new { x.RunId, x.EventId });
            entity.HasAlternateKey(x => new { x.RunId, x.SessionId });
        });
        modelBuilder.Entity<DecisionRound>(entity =>
        {
            entity.ToTable("decision_rounds", t => t.HasCheckConstraint("ck_round", "round_number > 0"));
            entity.HasKey(x => x.RoundId);
            entity.HasOne<DecisionSession>().WithMany().HasForeignKey(x => x.SessionId);
            entity.HasIndex(x => new { x.SessionId, x.RoundNumber }).IsUnique();
        });
        modelBuilder.Entity<ModelCall>(entity =>
        {
            entity.ToTable("model_calls", t => t.HasCheckConstraint("ck_call", "attempt_no > 0 AND (confidence IS NULL OR confidence BETWEEN 0 AND 1)"));
            entity.HasKey(x => x.CallId);
            entity.HasOne<DecisionSession>().WithMany().HasForeignKey(x => x.SessionId);
            entity.HasOne<DecisionRound>().WithMany().HasForeignKey(x => new { x.SessionId, x.RoundId })
                .HasPrincipalKey(x => new { x.SessionId, x.RoundId });
            entity.HasIndex(x => new { x.SessionId, x.CreatedAtWall });
            entity.HasIndex(x => new { x.SessionId, x.Step, x.AttemptNo }).IsUnique();
            entity.HasIndex(x => new { x.ProviderId, x.CreatedAtWall });
        });
        var events = modelBuilder.Entity<SimulationEvent>();
        events.HasOne<SimulationRun>().WithMany().HasForeignKey(x => x.RunId);
        events.HasOne<SimulationAgent>().WithMany().HasForeignKey(x => new { x.RunId, x.AgentId })
            .HasPrincipalKey(x => new { x.RunId, x.AgentId });
        events.HasOne<DecisionSession>().WithMany().HasForeignKey(x => new { x.RunId, x.AgentId, x.SessionId })
            .HasPrincipalKey(x => new { x.RunId, x.AgentId, x.SessionId });
        events.HasOne<SimulationEvent>().WithMany().HasForeignKey(x => new { x.RunId, x.CausationEventId })
            .HasPrincipalKey(x => new { x.RunId, x.EventId });
        events.HasIndex(x => new { x.SessionId, x.SequenceNo });
        var queue = modelBuilder.Entity<QueueEvent>();
        queue.HasOne<SimulationEvent>().WithMany().HasForeignKey(x => x.CausationEventId);
        queue.HasIndex(x => new { x.AgentId, x.Status, x.ScheduledAt });
        queue.HasIndex(x => x.AgentId).IsUnique().HasFilter("status IN ('claimed','running')");
        queue.ToTable(t => t.HasCheckConstraint("ck_lease", "status NOT IN ('claimed','running') OR (lease_until IS NOT NULL AND claimed_by IS NOT NULL)"));
        var memory = modelBuilder.Entity<AgentMemory>();
        memory.HasOne<SimulationAgent>().WithMany().HasForeignKey(x => x.AgentId);
        memory.HasOne<SimulationEvent>().WithMany().HasForeignKey(x => x.SourceEventId);
        memory.HasOne<ContactMemory>().WithMany().HasForeignKey(x => new { x.AgentId, x.ContactKey });
        memory.ToTable(t => t.HasCheckConstraint("ck_importance", "importance_score BETWEEN 0 AND 1"));
        var contact = modelBuilder.Entity<ContactMemory>();
        contact.HasOne<SimulationAgent>().WithMany().HasForeignKey(x => x.AgentId);
        contact.HasIndex(x => new { x.AgentId, x.LastSeenVirtual });
        var api = modelBuilder.Entity<ApiCallLog>();
        api.HasOne<SimulationEvent>().WithMany().HasForeignKey(x => x.EventId);
        api.HasIndex(x => new { x.OperationId, x.AttemptNo }).IsUnique();
        api.ToTable(t => t.HasCheckConstraint("ck_api_attempt", "attempt_no > 0"));
        modelBuilder.Entity<AgentState>().ToTable(t => t.HasCheckConstraint("ck_version", "version > 0"));
        modelBuilder.Entity<SimulationRun>().ToTable(t => t.HasCheckConstraint("ck_tokens", "token_budget > 0 AND tokens_used >= 0 AND tokens_reserved >= 0"));
        Status<SimulationRun>("status", "created running pause_requested pausing paused paused_provider resuming completed failed cancelled");
        Status<SimulationAgent>("lifecycle_status", "registered ready disabled deleted");
        Status<AgentState>("behavior_state", "active idle pause_search pause_platform left deleted");
        Status<QueueEvent>("status", "pending claimed running completed retry_scheduled failed cancelled interrupted");
        Status<DecisionSession>("status", "created collecting deliberating awaiting_observation ready_to_execute completed rejected failed stale");
        Status<ModelCall>("status", "pending running completed invalid_response provider_error rate_limited cancelled");
        Status<ApiCallLog>("status", "started succeeded rejected failed unknown reconciled");
        void Status<T>(string field, string values) where T : class => modelBuilder.Entity<T>().ToTable(t =>
            t.HasCheckConstraint($"ck_{typeof(T).Name}_{field}", $"{field} IN ('{values.Replace(" ", "','")}')"));
        foreach (var type in modelBuilder.Model.GetEntityTypes())
        {
            foreach (var fk in type.GetForeignKeys()) fk.DeleteBehavior = DeleteBehavior.Restrict;
            foreach (var property in type.GetProperties())
            {
                property.SetColumnName(Snake(property.Name));
                if (property.Name.EndsWith("Json")) property.SetColumnType("jsonb");
            }
        }
    }

    static string Snake(string text) => JsonNamingPolicy.SnakeCaseLower.ConvertName(text);
    static T ParseStatus<T>(string value) where T : struct => Enum.Parse<T>(value.Replace("_", ""), true);
}

public sealed class DesignFactory : IDesignTimeDbContextFactory<SimulationDbContext>
{
    public SimulationDbContext CreateDbContext(string[] args) => new(new DbContextOptionsBuilder<SimulationDbContext>()
        .UseNpgsql(Environment.GetEnvironmentVariable("ConnectionStrings__SimulationDb") ?? "Host=localhost;Port=1;Database=design_only").Options);
}
