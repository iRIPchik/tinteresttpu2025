namespace SimulationService.Domain;

public sealed class SimulationRun
{
    public Guid RunId { get; set; }
    public RunStatus Status { get; set; } = RunStatus.Created;
    public string ModelId { get; set; } = string.Empty;
    public string ModelProvider { get; set; } = string.Empty;
    public DateTimeOffset VirtualNow { get; set; }
    public long LastSequence { get; set; }
    public long TokensReserved { get; set; }
    public long TokenBudget { get; set; }
    public long TokensUsed { get; set; }
    public string ManifestJson { get; set; } = "{}";
    public string? CheckpointJson { get; set; }
    public DateTimeOffset StartedAtWall { get; set; }
    public DateTimeOffset? CompletedAtWall { get; set; }
    public DateTimeOffset UpdatedAtWall { get; set; }
    public ICollection<SimulationAgent> Agents { get; set; } = new List<SimulationAgent>();
}

public sealed class SimulationAgent
{
    public Guid AgentId { get; set; }
    public Guid RunId { get; set; }
    public SimulationRun? Run { get; set; }
    public string SiteUserId { get; set; } = string.Empty;
    public string PersonaJson { get; set; } = "{}";
    public string LifecycleStatus { get; set; } = "ready";
    public string? CurrentGoal { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public AgentCredential? Credential { get; set; }
    public AgentState? State { get; set; }
    public ICollection<QueueEvent> QueueEvents { get; set; } = new List<QueueEvent>();
}

public sealed class AgentCredential
{
    public Guid AgentId { get; set; }
    public SimulationAgent? Agent { get; set; }
    public string SecretRef { get; set; } = string.Empty;
    public string AuthStatus { get; set; } = "pending";
    public DateTimeOffset? TokenExpiresAt { get; set; }
    public string? LastAuthError { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class AgentState
{
    public Guid AgentId { get; set; }
    public SimulationAgent? Agent { get; set; }
    public int Version { get; set; } = 1;
    public string BehaviorState { get; set; } = "active";
    public string StateJson { get; set; } = "{}";
    public string CoefficientsJson { get; set; } = "{}";
    public DateTimeOffset UpdatedAtVirtual { get; set; }
}

public sealed class AgentMemory
{
    public Guid MemoryId { get; set; }
    public Guid AgentId { get; set; }
    public Guid? SourceEventId { get; set; }
    public string? ContactKey { get; set; }
    public string MemoryType { get; set; } = string.Empty;
    public decimal ImportanceScore { get; set; }
    public string ContentJson { get; set; } = "{}";
    public DateTimeOffset CreatedAtVirtual { get; set; }
}

public sealed class ContactMemory
{
    public Guid AgentId { get; set; }
    public string ContactKey { get; set; } = string.Empty;
    public string SiteUserId { get; set; } = string.Empty;
    public string RelationshipJson { get; set; } = "{}";
    public string SummaryJson { get; set; } = "{}";
    public DateTimeOffset? LastSeenVirtual { get; set; }
}

public sealed class QueueEvent
{
    public Guid QueueEventId { get; set; }
    public Guid AgentId { get; set; }
    public SimulationAgent? Agent { get; set; }
    public Guid? CausationEventId { get; set; }
    public string EventType { get; set; } = string.Empty;
    public DateTimeOffset ScheduledAt { get; set; }
    public DateTimeOffset VirtualAt { get; set; }
    public QueueEventStatus Status { get; set; } = QueueEventStatus.Pending;
    public int AttemptCount { get; set; }
    public DateTimeOffset? LeaseUntil { get; set; }
    public string? ClaimedBy { get; set; }
    public string? LastErrorJson { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string PayloadJson { get; set; } = "{}";
    public DateTimeOffset CreatedAtWall { get; set; }
    public DateTimeOffset UpdatedAtWall { get; set; }
}

public sealed class SimulationEvent
{
    public Guid EventId { get; set; }
    public Guid RunId { get; set; }
    public Guid? AgentId { get; set; }
    public Guid? SessionId { get; set; }
    public Guid? CausationEventId { get; set; }
    public long SequenceNo { get; set; }
    public string EventType { get; set; } = string.Empty;
    public DateTimeOffset OccurredAtVirtual { get; set; }
    public DateTimeOffset OccurredAtWall { get; set; }
    public string PayloadJson { get; set; } = "{}";
}

public sealed class ApiCallLog
{
    public Guid ApiCallId { get; set; }
    public Guid EventId { get; set; }
    public string ToolName { get; set; } = string.Empty;
    public string Status { get; set; } = "started";
    public int? HttpStatus { get; set; }
    public string OperationId { get; set; } = string.Empty;
    public string IdempotencyKey { get; set; } = string.Empty;
    public int AttemptNo { get; set; }
    public DateTimeOffset RequestedAtWall { get; set; }
    public string DetailsJson { get; set; } = "{}";
}

public sealed class DecisionSession
{
    public Guid SessionId { get; set; }
    public Guid RunId { get; set; }
    public Guid AgentId { get; set; }
    public Guid TriggerEventId { get; set; }
    public string Scope { get; set; } = "agent_step";
    public Guid QueueEventId { get; set; }
    public string Status { get; set; } = "created";
    public string ContextJson { get; set; } = "{}";
    public bool? DebateRequired { get; set; }
    public string? FirstRole { get; set; }
    public string? RequestedRole { get; set; }
    public string? SelectedAction { get; set; }
    public double? Uncertainty { get; set; }
    public string? ResultJson { get; set; }
    public DateTimeOffset? NextCheckAtVirtual { get; set; }
    public DateTimeOffset StartedAtVirtual { get; set; }
    public DateTimeOffset? CompletedAtVirtual { get; set; }
}

public sealed class DecisionRound
{
    public Guid RoundId { get; set; }
    public Guid SessionId { get; set; }
    public int RoundNumber { get; set; }
    public string ConsensusStatus { get; set; } = "open";
    public string SummaryJson { get; set; } = "{}";
    public DateTimeOffset StartedAtVirtual { get; set; }
    public DateTimeOffset? CompletedAtVirtual { get; set; }
}

public sealed class ModelCall
{
    public Guid CallId { get; set; }
    public Guid SessionId { get; set; }
    public Guid? RoundId { get; set; }
    public int Step { get; set; }
    public string RoleName { get; set; } = "";
    public string ProviderId { get; set; } = "";
    public string ModelId { get; set; } = "";
    public string Status { get; set; } = "running";
    public int AttemptNo { get; set; }
    public double? Confidence { get; set; }
    public int InputTokens { get; set; }
    public int OutputTokens { get; set; }
    public int ReservedTokens { get; set; }
    public int LatencyMs { get; set; }
    public string? ProviderRequestId { get; set; }
    public string ManifestId { get; set; } = "";
    public string PromptVersion { get; set; } = "";
    public string ToolSchemaVersion { get; set; } = "";
    public string RequestJson { get; set; } = "{}";
    public string? ResponseJson { get; set; }
    public string? ErrorJson { get; set; }
    public DateTimeOffset CreatedAtWall { get; set; }
}
