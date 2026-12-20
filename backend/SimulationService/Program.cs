using Microsoft.EntityFrameworkCore;
using SimulationService;
using SimulationService.Application;
using SimulationService.Contracts;
using SimulationService.Infrastructure;
using SimulationService.Infrastructure.Bridge;

if (args.Length == 0 || args[0] == "help")
{
    Console.WriteLine("validate <dir> | migrate | create <dir> | work|status|pause|resume|finish <run> | export <run> <dir>");
    return;
}
if (args[0] == "validate")
{
    var config = Experiment.Load(ResolveDirectory(args[1]));
    Console.WriteLine($"Valid: {config.Agents.Length} agents, {config.Tools.Count} tools");
    return;
}
var connection = Environment.GetEnvironmentVariable("ConnectionStrings__SimulationDb");
Wire.Check(!string.IsNullOrWhiteSpace(connection), "ConnectionStrings__SimulationDb is required");
var services = new ServiceCollection();
services.AddDbContextFactory<SimulationDbContext>(o => o.UseNpgsql(connection));
services.AddSingleton(TimeProvider.System);
services.AddSingleton<Store>();
await using var provider = services.BuildServiceProvider();
var store = provider.GetRequiredService<Store>();
await using var db = store.Open();
if (args[0] == "migrate")
{
    await db.Database.MigrateAsync();
    return;
}
if (args[0] == "create")
{
    Console.WriteLine(await store.Create(Experiment.Load(ResolveDirectory(args[1]))));
    return;
}
var id = Guid.Parse(args[1]);
var queue = new QueueService(store);
switch (args[0])
{
    case "work":
        using (var halt = new CancellationTokenSource())
        using (var http = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseCookies = false,
            PooledConnectionLifetime = TimeSpan.FromMinutes(5) }) { Timeout = Timeout.InfiniteTimeSpan })
        {
            Console.CancelKeyPress += (_, e) => { e.Cancel = true; halt.Cancel(); };
            await new Worker(store, queue, new SimulationController(store, new TokenCache(), http)).Run(id, halt.Token);
        }
        break;
    case "status":
        var run = await db.Runs.SingleAsync(r => r.RunId == id);
        Console.WriteLine(Wire.Json(new { status = run.Status.ToString(), now = store.Now(run), run.TokensUsed,
            run.TokensReserved, run.TokenBudget, run.LastSequence, queue = await db.QueueEvents.Where(q => q.Agent!.RunId == id)
                .GroupBy(q => q.Status).Select(g => new { status = g.Key, count = g.Count() }).ToListAsync() }));
        break;
    case "pause": case "resume": case "finish":
        await queue.Recover(id);
        await store.Control(id, args[0], args.Length == 3 ? long.Parse(args[2]) : 0);
        await queue.Recover(id);
        break;
    case "export": await Export.Write(store, id, args[2]); break;
    default: throw new ArgumentException("Unknown command");
}

static string ResolveDirectory(string path)
{
    if (Path.IsPathRooted(path) && Directory.Exists(path)) return path;
    var current = Directory.GetCurrentDirectory();
    for (var depth = 0; depth < 8; depth++)
    {
        var candidate = Path.GetFullPath(Path.Combine(current, path));
        if (Directory.Exists(candidate)) return candidate;
        var parent = Directory.GetParent(current);
        if (parent == null) break;
        current = parent.FullName;
    }
    return path;
}
