using AgentSandbox.Memory;
using Xunit;

namespace AgentSandbox.Tests;

public sealed class ConversationMemoryStoreTests
{
    [Fact]
    public async Task Memory_RestoresTurnsAndDeduplicatesObservedMessageIds()
    {
        var directory = Path.Combine(Path.GetTempPath(), "agent-memory-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ConversationMemoryStore(directory);
            var conversationId = Guid.NewGuid();
            var memory = await store.LoadAsync(conversationId, CancellationToken.None);
            var turn = new ConversationTurn(Guid.NewGuid(), "sender-1", "Hello", DateTimeOffset.UtcNow);

            Assert.True(ConversationMemoryStore.Observe(memory, turn));
            Assert.False(ConversationMemoryStore.Observe(memory, turn));
            await store.SaveAsync(memory, CancellationToken.None);

            var restored = await store.LoadAsync(conversationId, CancellationToken.None);
            Assert.Single(restored.RecentTurns);
            Assert.Contains("Hello", ConversationMemoryStore.BuildPromptMemory(restored));
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void IsCooldownActive_UsesLastConfirmedSendTime()
    {
        var now = DateTimeOffset.Parse("2026-11-27T12:00:00Z");
        var memory = new ConversationMemory
        {
            ConversationId = Guid.NewGuid(),
            LastSentAt = now.AddSeconds(-30)
        };

        Assert.True(ConversationMemoryStore.IsCooldownActive(memory, now, TimeSpan.FromSeconds(60)));
        Assert.False(ConversationMemoryStore.IsCooldownActive(memory, now.AddSeconds(30), TimeSpan.FromSeconds(60)));
        Assert.False(ConversationMemoryStore.IsCooldownActive(memory, now, TimeSpan.Zero));
    }
}
