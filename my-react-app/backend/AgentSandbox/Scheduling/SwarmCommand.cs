using System.Security.Cryptography;
using System.Text.Json;
using AgentSandbox.Models;

namespace AgentSandbox.Scheduling;

internal static class SwarmCommand
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    public static async Task<int> ExecuteAsync(
        string matrixPath, string conditionName, string outputPath, string ledgerPath,
        Func<string, string, RunnerConfig?, SwarmRuntime?, Task<int>> run)
    {
        matrixPath = Path.GetFullPath(matrixPath);
        var directory = Path.GetDirectoryName(matrixPath)!;
        var matrixBytes = await File.ReadAllBytesAsync(matrixPath);
        var matrix = JsonSerializer.Deserialize<ExperimentMatrix>(matrixBytes, Json)
            ?? throw new InvalidDataException("Missing experiment configuration.");
        var condition = matrix.Conditions.SingleOrDefault(item => item.Id == conditionName)
            ?? throw new InvalidDataException("Unknown experiment condition.");
        var manifestPath = Path.GetFullPath(matrix.Runner.ManifestPath, directory);
        var personaPath = Path.GetFullPath(matrix.Runner.PersonaFile, directory);
        var manifestBytes = await File.ReadAllBytesAsync(manifestPath);
        var personaBytes = await File.ReadAllBytesAsync(personaPath);
        var manifest = JsonSerializer.Deserialize<AgentManifest>(manifestBytes, Json)
            ?? throw new InvalidDataException("Missing cohort manifest.");
        var cohort = manifest.Agents.Take(matrix.AgentCount).ToArray();
        if (matrix.AgentCount is < 2 or > 50 || cohort.Length != matrix.AgentCount ||
            matrix.ActiveAgents is < 1 or > 8 || matrix.SiteConcurrency is < 1 or > 12 ||
            matrix.ModelConcurrency is < 1 or > 4 || matrix.VisitIntervalSeconds is < 1 or > 600 ||
            matrix.Runner.DurationSeconds is < 1 or > 86_400 ||
            string.IsNullOrWhiteSpace(manifest.CohortId) ||
            manifest.CohortId != matrix.Runner.CohortId ||
            manifest.Agents.Select(item => item.UserId).Distinct(StringComparer.Ordinal).Count() != manifest.Agents.Count ||
            manifest.Agents.Select(item => item.AgentId).Distinct(StringComparer.Ordinal).Count() != manifest.Agents.Count ||
            cohort.Any(item => string.IsNullOrWhiteSpace(item.UserId) || item.AgentId.Length is < 1 or > 64 ||
                !item.AgentId.All(c => char.IsAsciiLetterOrDigit(c) || c == '-') ||
                item.Email != $"{item.AgentId}@sandbox.invalid") ||
            condition.Ai is { Enabled: true } ai &&
            (ai.MaxTotalTokens is < 1 or > 15_000_000 || ai.MaxOutputTokens is < 1 or > 2048 ||
             ai.TimeoutSeconds is < 1 or > 120 || string.IsNullOrWhiteSpace(ai.ModelId) ||
             string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(ai.ApiKeyEnv)) ||
             !Uri.TryCreate(Environment.GetEnvironmentVariable(ai.BaseUrlEnv), UriKind.Absolute, out var modelUri) ||
             modelUri.Scheme != "https" || modelUri.UserInfo.Length != 0 || modelUri.Query.Length != 0 || modelUri.Fragment.Length != 0))
            throw new InvalidDataException("Invalid cohort, limits or model configuration. Set the required model environment variables for live conditions.");

        var root = Path.GetFullPath(outputPath);
        Directory.CreateDirectory(root);
        using var runLock = new FileStream(Path.Combine(root, ".run.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        var fullLedgerPath = Path.GetFullPath(ledgerPath);
        var provenance = new Provenance(condition.Id, condition.Factor, manifest.CohortId, Hash(matrixBytes),
            Hash(personaBytes), Hash(manifestBytes), cohort.Select(item => item.AgentId).ToArray(),
            condition.Ai?.ModelId, condition.Ai?.PromptVersion, Hash(System.Text.Encoding.UTF8.GetBytes(fullLedgerPath)));
        var manifestFile = Path.Combine(root, "swarm-run.json");
        var isResume = File.Exists(manifestFile);
        var identity = isResume
            ? JsonSerializer.Deserialize<RunIdentity>(await File.ReadAllBytesAsync(manifestFile), Json)
                ?? throw new InvalidDataException("Invalid run metadata.")
            : new RunIdentity(Guid.NewGuid(), DateTimeOffset.UtcNow, provenance);
        if (JsonSerializer.Serialize(identity.Provenance, Json) != JsonSerializer.Serialize(provenance, Json))
            throw new InvalidDataException("Resume requires the original cohort, configuration, condition and budget ledger.");
        if (File.Exists(Path.Combine(root, "swarm-result.json")))
            throw new InvalidDataException("This run already finished. Use a new directory and fresh cohort state for a new run.");
        if (condition.Ai?.Enabled == true)
            _ = new TokenBudget(condition.Ai.MaxTotalTokens, fullLedgerPath).Used;
        if (!isResume)
            await WriteAtomic(manifestFile, identity);
        var cohortHash = Hash(JsonSerializer.SerializeToUtf8Bytes(
            manifest.Agents.Select(item => item.UserId).Order(StringComparer.Ordinal)));
        var claims = Path.Combine(Path.GetDirectoryName(fullLedgerPath)!, "cohort-claims");
        Directory.CreateDirectory(claims);
        var claimPath = Path.Combine(claims, cohortHash + ".txt");
        try
        {
            await using var claim = new FileStream(claimPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            await claim.WriteAsync(System.Text.Encoding.ASCII.GetBytes(identity.RunId.ToString()));
        }
        catch (IOException) when (File.Exists(claimPath))
        {
            if (await File.ReadAllTextAsync(claimPath) != identity.RunId.ToString())
                throw new InvalidDataException("This cohort is already assigned to a different run. Seed fresh sandbox state.");
        }
        await WriteAtomic(Path.Combine(root, "run-config.json"), matrix);
        await WriteAtomic(Path.Combine(root, "cohort-manifest.json"), manifest);

        var stopFile = Path.Combine(root, "stop.request");
        if (File.Exists(stopFile))
            throw new InvalidDataException("A stop.request file is present. Move it away before resuming.");
        using var runtime = new SwarmRuntime(matrix.ActiveAgents, matrix.SiteConcurrency, matrix.ModelConcurrency,
            matrix.Runner.DurationSeconds, fullLedgerPath, stopFile);
        ConsoleCancelEventHandler handler = (_, eventArgs) =>
        {
            eventArgs.Cancel = true;
            runtime.Stop("interrupt");
        };
        Console.CancelKeyPress += handler;
        try
        {
            Console.WriteLine($"Swarm {identity.RunId} ({condition.Id}): {cohort.Length} agents.");
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var results = await Task.WhenAll(cohort.Select(async member =>
            {
                var config = matrix.Runner with
                {
                    AgentId = member.AgentId, ManifestEmail = member.Email, RunId = identity.RunId,
                    Ai = condition.Ai, PolicyVersion = condition.Id, ArtifactRoot = root,
                    OutputJsonl = Path.Combine(root, "agents", member.AgentId, "events.jsonl"),
                    VisitIntervalSeconds = matrix.VisitIntervalSeconds
                };
                int? code = null;
                string? error = null;
                try { code = await run("run", matrixPath, config, runtime); }
                catch (OperationCanceledException) when (runtime.Stopping.IsCancellationRequested) { }
                catch (Exception ex) { error = ex.GetType().Name; }
                return new { member.AgentId, exitCode = code, error };
            }));
            var used = condition.Ai?.Enabled == true ? new TokenBudget(condition.Ai.MaxTotalTokens, fullLedgerPath).Used : 0;
            var result = new
            {
                identity.RunId, condition = condition.Id, stopReason = runtime.StopReason ?? "steps_complete",
                finishedAt = DateTimeOffset.UtcNow, elapsedSeconds = watch.Elapsed.TotalSeconds,
                ledgerTokens = used, http = runtime.Metrics.OrderBy(pair => pair.Key).ToDictionary(),
                agents = results
            };
            var completed = runtime.StopReason is null or "duration_limit" && results.All(item => item.error is null && item.exitCode is null or 0);
            await WriteAtomic(Path.Combine(root, completed ? "swarm-result.json" : "swarm-interrupted.json"), result);
            Console.WriteLine($"Swarm stopped: {result.stopReason}; ledger tokens={used}; agents with errors={results.Count(item => item.error is not null || item.exitCode > 0)}.");
            return completed ? 0 : 1;
        }
        finally
        {
            Console.CancelKeyPress -= handler;
        }
    }

    internal static async Task WriteAtomic<T>(string path, T value)
    {
        var temp = path + ".tmp";
        await File.WriteAllBytesAsync(temp, JsonSerializer.SerializeToUtf8Bytes(value, Json));
        File.Move(temp, path, overwrite: true);
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();

    private sealed record RunIdentity(Guid RunId, DateTimeOffset CreatedAt, Provenance Provenance);
    private sealed record Provenance(string Condition, string Factor, string CohortId, string ConfigSha256,
        string PersonaSha256, string ManifestSha256, string[] AgentIds, string? ModelId, string? PromptVersion,
        string LedgerPathSha256);

    private sealed record ExperimentMatrix(RunnerConfig Runner, ExperimentCondition[] Conditions,
        int AgentCount = 8, int ActiveAgents = 2, int SiteConcurrency = 4,
        int ModelConcurrency = 1, int VisitIntervalSeconds = 5);
    private sealed record ExperimentCondition(string Id, string Factor, AiRunnerConfig? Ai);
}
