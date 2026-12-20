using System.Threading.Channels;
using Prometheus;
using SkiaSharp;

namespace TInterestAPI.Services;

public sealed record AvatarImageProcessingResult(bool Succeeded, string? Error, bool IsBusy = false)
{
    public static AvatarImageProcessingResult Success { get; } = new(true, null);
    public static AvatarImageProcessingResult Busy { get; } = new(false, "Upload processing is busy.", true);
}

public interface IAvatarImageProcessingQueue
{
    Task<AvatarImageProcessingResult> EnqueueAsync(
        string inputPath,
        string outputPath,
        bool isWebp,
        int maxDimension,
        CancellationToken cancellationToken);
}

public sealed class AvatarImageProcessingQueue : BackgroundService, IAvatarImageProcessingQueue
{
    private sealed record WorkItem(
        string InputPath,
        string OutputPath,
        bool IsWebp,
        int MaxDimension,
        CancellationToken RequestCancellation,
        TaskCompletionSource<AvatarImageProcessingResult> Completion);

    private readonly Channel<WorkItem> _queue;
    private readonly ILogger<AvatarImageProcessingQueue> _logger;
    private readonly int _workerCount;
    private readonly TimeSpan _queueWaitTimeout;
    private readonly Func<string, string, bool, int, CancellationToken, Task> _processor;
    private long _queued;
    private static readonly Gauge QueueDepth = Metrics.CreateGauge(
        "tinterest_avatar_processing_queue_depth",
        "Number of avatar image processing items waiting in the bounded queue.");
    private static readonly Counter Accepted = Metrics.CreateCounter(
        "tinterest_avatar_processing_accepted_total",
        "Number of avatar processing items accepted by the bounded queue.");
    private static readonly Counter Busy = Metrics.CreateCounter(
        "tinterest_avatar_processing_busy_total",
        "Number of avatar processing requests rejected because the queue was full.");
    private static readonly Counter Failed = Metrics.CreateCounter(
        "tinterest_avatar_processing_failed_total",
        "Number of avatar processing items that failed.");

    public AvatarImageProcessingQueue(
        IConfiguration configuration,
        ILogger<AvatarImageProcessingQueue> logger)
        : this(
            configuration.GetValue("Uploads:AvatarProcessingQueueCapacity", 4),
            configuration.GetValue("Uploads:AvatarProcessingWorkers", 2),
            TimeSpan.FromSeconds(Math.Clamp(
                configuration.GetValue("Uploads:AvatarProcessingQueueWaitSeconds", 10),
                1,
                60)),
            logger,
            ProcessWithSkiaAsync)
    {
    }

    internal AvatarImageProcessingQueue(
        int capacity,
        int workerCount,
        TimeSpan queueWaitTimeout,
        ILogger<AvatarImageProcessingQueue> logger,
        Func<string, string, bool, int, CancellationToken, Task> processor)
    {
        if (capacity <= 0)
            throw new ArgumentOutOfRangeException(nameof(capacity));
        if (workerCount <= 0)
            throw new ArgumentOutOfRangeException(nameof(workerCount));

        _queue = Channel.CreateBounded<WorkItem>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = false,
            SingleWriter = false
        });
        _workerCount = workerCount;
        _queueWaitTimeout = queueWaitTimeout;
        _logger = logger;
        _processor = processor;
    }

    public async Task<AvatarImageProcessingResult> EnqueueAsync(
        string inputPath,
        string outputPath,
        bool isWebp,
        int maxDimension,
        CancellationToken cancellationToken)
    {
        var completion = new TaskCompletionSource<AvatarImageProcessingResult>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var work = new WorkItem(
            inputPath,
            outputPath,
            isWebp,
            maxDimension,
            cancellationToken,
            completion);
        Interlocked.Increment(ref _queued);
        QueueDepth.Set(Interlocked.Read(ref _queued));
        using var queueWait = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        queueWait.CancelAfter(_queueWaitTimeout);
        try
        {
            await _queue.Writer.WriteAsync(work, queueWait.Token);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            Interlocked.Decrement(ref _queued);
            QueueDepth.Set(Interlocked.Read(ref _queued));
            Busy.Inc();
            return AvatarImageProcessingResult.Busy;
        }
        catch (OperationCanceledException)
        {
            Interlocked.Decrement(ref _queued);
            QueueDepth.Set(Interlocked.Read(ref _queued));
            throw;
        }
        catch (ChannelClosedException)
        {
            Interlocked.Decrement(ref _queued);
            QueueDepth.Set(Interlocked.Read(ref _queued));
            return AvatarImageProcessingResult.Busy;
        }
        Accepted.Inc();
        try
        {
            return await completion.Task.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // The caller owns the temporary files. Wait until the worker has
            // stopped touching them before the controller's finally block deletes them.
            try
            {
                await completion.Task;
            }
            catch (OperationCanceledException)
            {
                // Expected when the worker observes the request cancellation.
            }

            throw;
        }
    }

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
        => Task.WhenAll(Enumerable.Range(0, _workerCount).Select(_ => ConsumeAsync(stoppingToken)));

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        _queue.Writer.TryComplete();
        await base.StopAsync(cancellationToken);
    }

    private async Task ConsumeAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var work in _queue.Reader.ReadAllAsync(stoppingToken))
            {
                Interlocked.Decrement(ref _queued);
                QueueDepth.Set(Interlocked.Read(ref _queued));
                using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                    stoppingToken,
                    work.RequestCancellation);
                try
                {
                    linkedCancellation.Token.ThrowIfCancellationRequested();
                    await _processor(
                        work.InputPath,
                        work.OutputPath,
                        work.IsWebp,
                        work.MaxDimension,
                        linkedCancellation.Token);
                    work.Completion.TrySetResult(AvatarImageProcessingResult.Success);
                }
                catch (OperationCanceledException) when (linkedCancellation.IsCancellationRequested)
                {
                    work.Completion.TrySetCanceled(linkedCancellation.Token);
                }
                catch (Exception exception)
                {
                    _logger.LogWarning(exception, "Avatar image processing failed.");
                    Failed.Inc();
                    work.Completion.TrySetResult(
                        new AvatarImageProcessingResult(false, "Изображение повреждено или не поддерживается"));
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            while (_queue.Reader.TryRead(out var abandoned))
            {
                Interlocked.Decrement(ref _queued);
                QueueDepth.Set(Interlocked.Read(ref _queued));
                abandoned.Completion.TrySetCanceled(stoppingToken);
            }
        }
    }

    internal static async Task ProcessWithSkiaAsync(
        string inputPath,
        string outputPath,
        bool isWebp,
        int maxDimension,
        CancellationToken cancellationToken)
    {
        var metadata = SkiaImageProcessing.Identify(inputPath);
        if (metadata.Width > maxDimension || metadata.Height > maxDimension)
        {
            throw new InvalidDataException("Image dimensions are invalid.");
        }

        if (isWebp)
            return;

        using var image = SkiaImageProcessing.DecodeOriented(inputPath);
        using var resized = image.Width > 1920 || image.Height > 1920
            ? SkiaImageProcessing.Resize(
                image,
                image.Width >= image.Height
                    ? 1920
                    : Math.Max(1, (int)Math.Round(image.Width * (1920d / image.Height))),
                image.Height >= image.Width
                    ? 1920
                    : Math.Max(1, (int)Math.Round(image.Height * (1920d / image.Width))))
            : image.Copy();

        await SkiaImageProcessing.SaveAsync(
            resized,
            outputPath,
            SKEncodedImageFormat.Webp,
            80,
            cancellationToken);
    }
}
