using Xunit;

namespace TInterestAPI.Tests;

public sealed class RuntimeMetricsServiceTests
{
    [Fact]
    public void TInterestRuntimeSnapshot_IsNonNegative()
    {
        var snapshot = TInterestAPI.Services.RuntimeMetricsService.ReadSnapshot();

        Assert.True(snapshot.WorkingSetBytes > 0);
        Assert.True(snapshot.GcHeapBytes >= 0);
        Assert.True(snapshot.AvailableWorkerThreads >= 0);
        Assert.True(snapshot.AvailableIoThreads >= 0);
    }

    [Fact]
    public void MessengerRuntimeSnapshot_IsNonNegative()
    {
        var snapshot = MessengerService.Services.RuntimeMetricsService.ReadSnapshot();

        Assert.True(snapshot.WorkingSetBytes > 0);
        Assert.True(snapshot.GcHeapBytes >= 0);
        Assert.True(snapshot.AvailableWorkerThreads >= 0);
        Assert.True(snapshot.AvailableIoThreads >= 0);
    }

    [Fact]
    public void NotificationRuntimeSnapshot_IsNonNegative()
    {
        var snapshot = NotificationService.Services.RuntimeMetricsService.ReadSnapshot();

        Assert.True(snapshot.WorkingSetBytes > 0);
        Assert.True(snapshot.GcHeapBytes >= 0);
        Assert.True(snapshot.AvailableWorkerThreads >= 0);
        Assert.True(snapshot.AvailableIoThreads >= 0);
    }

    [Fact]
    public void StorageRuntimeSnapshot_IsNonNegative()
    {
        var snapshot = StorageService.RuntimeMetricsService.ReadSnapshot();

        Assert.True(snapshot.WorkingSetBytes > 0);
        Assert.True(snapshot.GcHeapBytes >= 0);
        Assert.True(snapshot.AvailableWorkerThreads >= 0);
        Assert.True(snapshot.AvailableIoThreads >= 0);
    }
}
