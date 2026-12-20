namespace SimulationService.Domain;

public enum RunStatus
{
    Created,
    Running,
    PauseRequested,
    Pausing,
    Paused,
    PausedProvider,
    Resuming,
    Completed,
    Failed,
    Cancelled
}

public enum QueueEventStatus
{
    Pending,
    Claimed,
    Running,
    Completed,
    RetryScheduled,
    Failed,
    Cancelled,
    Interrupted
}
