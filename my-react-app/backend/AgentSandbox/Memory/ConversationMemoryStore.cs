using System.Text.Json;

namespace AgentSandbox.Memory;

public sealed record ConversationTurn(Guid MessageId, string SenderId, string Text, DateTimeOffset CreatedAt);

public sealed class ConversationMemory
{
    public Guid ConversationId { get; init; }
    public List<Guid> ProcessedMessageIds { get; init; } = [];
    public List<ConversationTurn> RecentTurns { get; init; } = [];
    public int SentCount { get; set; }
    public DateTimeOffset? CooldownUntil { get; set; }
    public DateTimeOffset? LastSentAt { get; set; }
    public Guid? PendingActionId { get; set; }
    public Guid? MatchEventId { get; set; }
    public Guid? LastObservedEventId { get; set; }
    public string? PendingReplyText { get; set; }
    public bool InitiationFailed { get; set; }
}

public sealed class ConversationMemoryStore(string directory)
{
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public string PathFor(Guid conversationId) =>
        Path.Combine(directory, conversationId.ToString("N") + ".json");

    public async Task<ConversationMemory> LoadAsync(Guid conversationId, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(directory);
        var path = PathFor(conversationId);
        if (!File.Exists(path))
            return new ConversationMemory { ConversationId = conversationId };

        var memory = JsonSerializer.Deserialize<ConversationMemory>(
            await File.ReadAllTextAsync(path, cancellationToken), Options);
        return memory is not null && memory.ConversationId == conversationId
            ? memory
            : throw new InvalidDataException("Conversation memory has a mismatched conversation ID.");
    }

    public async Task SaveAsync(ConversationMemory memory, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(directory);
        var tempPath = PathFor(memory.ConversationId) + "." + Guid.NewGuid().ToString("N") + ".tmp";
        await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(memory, Options), cancellationToken);
        File.Move(tempPath, PathFor(memory.ConversationId), overwrite: true);
    }

    public static bool Observe(ConversationMemory memory, ConversationTurn turn)
    {
        if (turn.MessageId == Guid.Empty || memory.ProcessedMessageIds.Contains(turn.MessageId))
            return false;

        memory.ProcessedMessageIds.Add(turn.MessageId);
        memory.RecentTurns.Add(turn);
        if (memory.RecentTurns.Count > 24)
            memory.RecentTurns.RemoveRange(0, memory.RecentTurns.Count - 24);
        return true;
    }

    public static bool IsCooldownActive(
        ConversationMemory memory,
        DateTimeOffset now,
        TimeSpan cooldown) =>
        cooldown > TimeSpan.Zero &&
        memory.LastSentAt is DateTimeOffset lastSentAt &&
        now < lastSentAt + cooldown;

    public static string BuildPromptMemory(ConversationMemory memory) =>
        string.Join('\n', memory.RecentTurns
            .TakeLast(12)
            .Select(turn => $"{turn.SenderId}: {turn.Text}"));
}
