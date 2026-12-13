namespace TInterestAPI.Data;

/// <summary>
/// Append-only record of one synthetic agent observation, decision, or API outcome.
/// </summary>
public class SimulationEvent
{
    public Guid EventId { get; set; } = Guid.NewGuid();
    public Guid RunId { get; set; }
    public int SchemaVersion { get; set; } = 1;
    public string AgentId { get; set; } = null!;
    public string EventType { get; set; } = null!;
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
    public string PolicyVersion { get; set; } = null!;
    public bool Synthetic { get; set; } = true;

    public string? CandidateId { get; set; }
    public Guid? ImpressionEventId { get; set; }
    public Guid? CausationEventId { get; set; }
    public Guid? ConversationId { get; set; }
    public Guid? MessageId { get; set; }
    public string? AgentSnapshotId { get; set; }
    public string? CandidateSnapshotId { get; set; }
    public string? ModelId { get; set; }
    public string? PromptVersion { get; set; }
    public bool? UsedFallback { get; set; }
    public string? Source { get; set; }
    public string? CandidateSetId { get; set; }
    public int? Rank { get; set; }
    public double? Score { get; set; }
    public string? ClusterRankJson { get; set; }
    public string? MatchSessionId { get; set; }

    public int? ApiStatus { get; set; }
    public bool? IsMutual { get; set; }
    public bool? Disliked { get; set; }
    public string? DecisionReason { get; set; }

    public string? Operation { get; set; }
    public int? HttpStatus { get; set; }
    public string? ErrorCode { get; set; }
    public bool? Retryable { get; set; }
}
