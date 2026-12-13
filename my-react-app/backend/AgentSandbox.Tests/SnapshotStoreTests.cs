using AgentSandbox.Snapshots;
using System.Text.Json;
using Xunit;

namespace AgentSandbox.Tests;

public sealed class SnapshotStoreTests
{
    [Fact]
    public async Task WriteAsync_UsesStableContentAddressedIdsAndPreservesChangedSnapshots()
    {
        var directory = Path.Combine(Path.GetTempPath(), "agent-snapshots-" + Guid.NewGuid().ToString("N"));
        try
        {
            var store = new SnapshotStore(directory);
            var first = await store.WriteAsync("candidate", new { id = "candidate-a", bio = "likes books" });
            var same = await store.WriteAsync("candidate", new { id = "candidate-a", bio = "likes books" });
            var changed = await store.WriteAsync("candidate", new { id = "candidate-a", bio = "likes hiking" });

            Assert.Equal(first, same);
            Assert.NotEqual(first, changed);
            Assert.Equal(2, Directory.GetFiles(directory, "*.json").Length);
            using var saved = JsonDocument.Parse(await File.ReadAllTextAsync(
                Directory.GetFiles(directory, $"candidate-{first}.json")[0]));
            Assert.Equal("likes books", saved.RootElement.GetProperty("bio").GetString());
        }
        finally
        {
            if (Directory.Exists(directory))
                Directory.Delete(directory, recursive: true);
        }
    }
}
