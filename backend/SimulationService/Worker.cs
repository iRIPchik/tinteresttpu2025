using Microsoft.EntityFrameworkCore;
using SimulationService.Application;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure;
using SimulationService.Infrastructure.Bridge;

namespace SimulationService;

public sealed class Worker(Store store, QueueService queue, SimulationController controller)
{
    public async Task Run(Guid runId, CancellationToken stopping)
    {
        await using var db = store.Open();
        var run = await db.Runs.AsNoTracking().SingleAsync(r => r.RunId == runId, stopping);
        var config = Wire.Read<Manifest>(run.ManifestJson).Config;
        config.Validate();
        Wire.Check(!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(config.Settings.KeyRef)), "missing_model_secret");
        foreach (var agent in config.Agents)
        {
            var secret = Environment.GetEnvironmentVariable(agent.SecretRef);
            Wire.Check(!string.IsNullOrWhiteSpace(secret), "missing_account_secret:" + agent.SecretRef);
            var login = Wire.Read<Login>(secret!);
            Wire.Check(!string.IsNullOrWhiteSpace(login.Email) && !string.IsNullOrWhiteSpace(login.Password), "invalid_account_secret");
        }
        var slots = config.Settings.Parallelism;
        var running = new List<Task>();
        try
        {
            while (!stopping.IsCancellationRequested)
            {
                await queue.Recover(runId, stopping);
                var status = await db.Runs.Where(r => r.RunId == runId).Select(r => r.Status).SingleAsync(stopping);
                if (status != RunStatus.Running) break;
                foreach (var finished in running.Where(t => t.IsCompleted).ToArray())
                {
                    running.Remove(finished);
                    await finished;
                }
                while (running.Count < slots && await queue.Claim(runId, slots, stopping) is { } lease)
                    running.Add(Process(lease, stopping));
                if (running.Count == 0 && !await db.QueueEvents.AnyAsync(q => q.Agent!.RunId == runId &&
                    (q.Status == QueueEventStatus.Pending || q.Status == QueueEventStatus.RetryScheduled ||
                     q.Status == QueueEventStatus.Running || q.Status == QueueEventStatus.Interrupted), stopping))
                {
                    await store.Control(runId, "finish");
                    break;
                }
                await Task.Delay(500, stopping);
            }
        }
        catch (OperationCanceledException) when (stopping.IsCancellationRequested) { }
        finally
        {
            if (stopping.IsCancellationRequested && await db.Runs.AnyAsync(r => r.RunId == runId && r.Status == RunStatus.Running))
                await store.Control(runId, "pause");
            await Task.WhenAll(running);
            await queue.Recover(runId);
        }
    }

    async Task Process(Lease lease, CancellationToken stopping)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stopping);
        var renewal = queue.Renew(lease, lifetime.Token);
        try { await controller.Handle(lease, lifetime.Token); }
        catch (Exception ex)
        {
            if (ex is not (StopStepException or OperationCanceledException))
                Console.Error.WriteLine($"Task {lease.TaskId}: {ex.GetType().Name}");
            await queue.Interrupt(lease, ex);
        }
        finally
        {
            await lifetime.CancelAsync();
            try { await renewal; } catch (OperationCanceledException) { }
        }
    }
}
