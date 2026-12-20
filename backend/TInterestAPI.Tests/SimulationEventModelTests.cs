using Microsoft.EntityFrameworkCore;
using TInterestAPI.Data;
using Xunit;

namespace TInterestAPI.Tests;

public class SimulationEventModelTests
{
    [Fact]
    public void SimulationEventModel_UsesAppendOnlyEventIdentityAndRunAgentIndexes()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=localhost;Database=metadata-only;Username=test;Password=test")
            .Options;

        using var context = new AppDbContext(options);
        var entity = context.Model.FindEntityType(typeof(SimulationEvent));

        Assert.NotNull(entity);
        Assert.Equal("SimulationEvents", entity!.GetTableName());

        var primaryKey = entity.FindPrimaryKey();
        Assert.NotNull(primaryKey);
        Assert.Equal(new[] { nameof(SimulationEvent.EventId) },
            primaryKey!.Properties.Select(property => property.Name));

        var indexes = entity.GetIndexes()
            .Select(index => string.Join(",", index.Properties.Select(property => property.Name)))
            .ToHashSet(StringComparer.Ordinal);

        Assert.Contains("RunId,OccurredAt", indexes);
        Assert.Contains("AgentId,OccurredAt", indexes);
        Assert.Contains("EventType,OccurredAt", indexes);

        Assert.Equal("jsonb", entity.FindProperty(nameof(SimulationEvent.ClusterRankJson))!.GetColumnType());
        Assert.False(entity.GetForeignKeys().Any());
    }
}
