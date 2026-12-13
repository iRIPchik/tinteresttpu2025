namespace AgentSandbox.Scheduling;

internal sealed class SwarmRuntime : IDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly Dictionary<string, int> _streak = new();
    private readonly object _sync = new();
    private string? _reason;

    public SwarmRuntime(int agents, int site, int model, int seconds, string ledgerPath, string? stopFile = null)
    {
        Visits = new(agents, agents);
        Site = new(site, site);
        Model = new(model, model);
        LedgerPath = ledgerPath;
        var clock = System.Diagnostics.Stopwatch.StartNew();
        Timer = new Timer(_ =>
        {
            if (stopFile is not null && File.Exists(stopFile))
                Stop("stop_file");
            else if (clock.Elapsed.TotalSeconds >= seconds)
                Stop("duration_limit");
        }, null, TimeSpan.FromMilliseconds(250), TimeSpan.FromMilliseconds(250));
    }

    private Timer Timer { get; }
    public SemaphoreSlim Visits { get; }
    private SemaphoreSlim Site { get; }
    private SemaphoreSlim Model { get; }
    public string LedgerPath { get; }
    public CancellationToken Stopping => _stop.Token;
    public string? StopReason => Volatile.Read(ref _reason);
    public System.Collections.Concurrent.ConcurrentDictionary<string, int> Metrics { get; } = new();

    public void Count(string key) => Metrics.AddOrUpdate(key, 1, (_, count) => count + 1);

    public void Stop(string reason)
    {
        if (Interlocked.CompareExchange(ref _reason, reason, null) is null)
            _stop.Cancel();
    }

    public HttpClient Client(string service, TimeSpan timeout, Uri? address = null, HttpMessageHandler? transport = null)
    {
        var client = new HttpClient(new BoundedHandler(this, service,
            service == "model" ? Model : Site,
            transport ?? new HttpClientHandler { AllowAutoRedirect = false })) { Timeout = timeout };
        if (address is not null)
            client.BaseAddress = address;
        return client;
    }

    private void Observe(string service, int status)
    {
        Count($"{service}_requests");
        if (status is < 200 or >= 300)
            Count($"{service}_http_{status}");
        if (service == "model" && status is 401 or 403)
        {
            Stop("model_auth_failed");
            return;
        }
        lock (_sync)
        {
            var failures = status is 0 or 429 or >= 500 ? _streak.GetValueOrDefault(service) + 1 : 0;
            _streak[service] = failures;
            if (failures >= 5)
                Stop($"{service}_repeated_failures");
        }
    }

    public void Dispose()
    {
        using var stopped = new ManualResetEvent(false);
        if (Timer.Dispose(stopped))
            stopped.WaitOne();
        Visits.Dispose();
        Site.Dispose();
        Model.Dispose();
        _stop.Dispose();
    }

    private sealed class BoundedHandler(SwarmRuntime runtime, string service, SemaphoreSlim limit, HttpMessageHandler transport)
        : DelegatingHandler(transport)
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await limit.WaitAsync(cancellationToken);
            try
            {
                var response = await base.SendAsync(request, cancellationToken);
                runtime.Observe(service, (int)response.StatusCode);
                return response;
            }
            catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
            {
                if (!runtime.Stopping.IsCancellationRequested)
                    runtime.Observe(service, 0);
                throw;
            }
            finally
            {
                limit.Release();
            }
        }
    }
}
