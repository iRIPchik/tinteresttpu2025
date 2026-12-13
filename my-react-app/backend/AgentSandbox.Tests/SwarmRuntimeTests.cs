using System.Net;
using AgentSandbox.Scheduling;
using Xunit;

namespace AgentSandbox.Tests;

public sealed class SwarmRuntimeTests
{
    [Fact]
    public async Task SiteAndMessengerShareOneRequestLimitButModelUsesItsOwn()
    {
        using var runtime = new SwarmRuntime(2, 1, 1, 30, "unused");
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var messengerStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var site = runtime.Client("site", TimeSpan.FromSeconds(5), transport: new FakeTransport(async token =>
        {
            firstStarted.SetResult();
            await releaseFirst.Task.WaitAsync(token);
            return HttpStatusCode.OK;
        }));
        using var messenger = runtime.Client("messenger", TimeSpan.FromSeconds(5), transport: new FakeTransport(_ =>
        {
            messengerStarted.SetResult();
            return Task.FromResult(HttpStatusCode.OK);
        }));
        using var model = runtime.Client("model", TimeSpan.FromSeconds(5),
            transport: new FakeTransport(_ => Task.FromResult(HttpStatusCode.OK)));
        var first = site.GetAsync("http://unit.test/");
        await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var waiting = messenger.GetAsync("http://unit.test/");
        using var modelReply = await model.GetAsync("http://unit.test/");
        Assert.False(messengerStarted.Task.IsCompleted);
        releaseFirst.SetResult();
        using var siteReply = await first;
        using var messengerReply = await waiting;
        Assert.True(messengerStarted.Task.IsCompletedSuccessfully);
        Assert.Equal(1, runtime.Metrics["messenger_requests"]);
    }

    [Fact]
    public async Task StopsSwarmOnModelAuthenticationFailure()
    {
        using var runtime = new SwarmRuntime(2, 2, 1, 30, "unused");
        using var model = runtime.Client("model", TimeSpan.FromSeconds(5),
            transport: new FakeTransport(_ => Task.FromResult(HttpStatusCode.Unauthorized)));
        using var response = await model.GetAsync("http://unit.test/");
        Assert.True(runtime.Stopping.IsCancellationRequested);
        Assert.Equal("model_auth_failed", runtime.StopReason);
        Assert.Equal(1, runtime.Metrics["model_http_401"]);
    }

    private sealed class FakeTransport(Func<CancellationToken, Task<HttpStatusCode>> handler) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            new(await handler(token));
    }
}
