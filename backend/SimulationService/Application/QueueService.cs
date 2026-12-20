using Microsoft.EntityFrameworkCore;
using SimulationService.Contracts;
using SimulationService.Domain;
using SimulationService.Infrastructure;

namespace SimulationService.Application;

public sealed class QueueService(Store store)
{
    static readonly TimeSpan LeaseTime = TimeSpan.FromMinutes(2);

    // Claim and count slots under the same run lock, including across worker processes.
    public Task<Lease?> Claim(Guid runId, int slots, CancellationToken ct = default) => store.Write<Lease?>(runId, async tx =>
    {
        if (tx.Run.Status != RunStatus.Running) return null;
        var tasks = tx.Db.QueueEvents.Where(q => q.Agent!.RunId == runId);
        var active = tasks.Where(q => q.Status == QueueEventStatus.Running || q.Status == QueueEventStatus.Claimed);
        if (await active.CountAsync(ct) >= slots) return null;
        var task = await tasks.Where(q => (q.Status == QueueEventStatus.Pending || q.Status == QueueEventStatus.RetryScheduled)
            && q.ScheduledAt <= tx.Now && q.Agent!.LifecycleStatus == "ready" && !active.Any(a => a.AgentId == q.AgentId))
            .OrderBy(q => q.ScheduledAt).ThenBy(q => q.CreatedAtWall).FirstOrDefaultAsync(ct);
        if (task == null) return null;
        task.ClaimedBy = Guid.NewGuid().ToString("N");
        task.LeaseUntil = tx.Wall + LeaseTime;
        task.AttemptCount++;
        task.UpdatedAtWall = tx.Wall;
        task.Status = QueueEventStatus.Claimed;
        await tx.Db.SaveChangesAsync(ct);
        task.Status = QueueEventStatus.Running;
        return new Lease(runId, task.AgentId, task.QueueEventId, task.ClaimedBy);
    }, ct);

    public async Task Renew(Lease lease, CancellationToken ct)
    {
        using var timer = new PeriodicTimer(LeaseTime / 4);
        while (await timer.WaitForNextTickAsync(ct))
        {
            await using var db = store.Open();
            var now = store.Wall;
            if (await db.QueueEvents.Where(q => q.QueueEventId == lease.TaskId && q.ClaimedBy == lease.Owner && q.LeaseUntil > now)
                .ExecuteUpdateAsync(b => b.SetProperty(q => q.LeaseUntil, now + LeaseTime), ct) == 0) return;
        }
    }

    public Task Recover(Guid runId, CancellationToken ct = default) => store.Write(runId, async tx =>
    {
        var db = tx.Db;
        var tasks = db.QueueEvents.Where(q => q.Agent!.RunId == runId);
        var expired = await tasks.Where(q => q.LeaseUntil <= tx.Wall || q.Status == QueueEventStatus.Interrupted).ToListAsync(ct);
        foreach (var task in expired)
        {
            task.Status = QueueEventStatus.Interrupted;
            task.ClaimedBy = null;
            task.LeaseUntil = null;
            tx.Add("queue_interrupted", new { task.QueueEventId }, task.AgentId, cause: task.CausationEventId);
            await db.SaveChangesAsync(ct);
            var session = await db.DecisionSessions.SingleOrDefaultAsync(s => s.QueueEventId == task.QueueEventId, ct);
            if (session != null)
            {
                foreach (var call in await db.ModelCalls.Where(c => c.SessionId == session.SessionId && c.Status == "running").ToListAsync(ct))
                {
                    // A provider may have billed an interrupted request. Keep the upper bound charged.
                    tx.Run.TokensReserved -= call.ReservedTokens;
                    tx.Run.TokensUsed += call.ReservedTokens;
                    call.Status = "cancelled";
                    call.ErrorJson = Wire.Json(new { reason = "lost_worker", estimated = true });
                }
            }
            // HTTP replay is fenced by operation id; pending writes must reconcile before retry.
            task.Status = session?.CompletedAtVirtual != null ? QueueEventStatus.Completed : QueueEventStatus.Pending;
        }
        await db.SaveChangesAsync(ct);
        if (tx.Run.Status == RunStatus.PauseRequested && !await tasks.AnyAsync(q => q.Status == QueueEventStatus.Running, ct))
            tx.Run.Status = RunStatus.Paused;
        return true;
    }, ct);

    public Task Interrupt(Lease lease, Exception error) => store.Write(lease.RunId, async tx =>
    {
        if (!await tx.Db.QueueEvents.AnyAsync(q => q.QueueEventId == lease.TaskId && q.ClaimedBy == lease.Owner)) return false;
        var task = await tx.Db.QueueEvents.SingleAsync(q => q.QueueEventId == lease.TaskId);
        var status = error is StopStepException or OperationCanceledException ? QueueEventStatus.Interrupted :
            task.AttemptCount >= 3 ? QueueEventStatus.Failed : QueueEventStatus.RetryScheduled;
        var code = error is InvalidDataException ? error.Message : error.GetType().Name;
        await tx.Release(lease, status, code);
        if (status == QueueEventStatus.Failed)
        {
            var session = await tx.Db.DecisionSessions.SingleOrDefaultAsync(s => s.QueueEventId == task.QueueEventId);
            if (session != null) { session.Status = "failed"; session.CompletedAtVirtual = tx.Now; }
            tx.Add("step_failed", new { code }, lease.AgentId, session?.SessionId, task.CausationEventId);
            if (task.EventType == "agent_wake")
                await tx.Db.QueueEvents.Where(q => q.AgentId == lease.AgentId && q.EventType == "poll" && q.Status == QueueEventStatus.Pending)
                    .ExecuteUpdateAsync(b => b.SetProperty(q => q.Status, QueueEventStatus.Cancelled));
        }
        return true;
    });
}
