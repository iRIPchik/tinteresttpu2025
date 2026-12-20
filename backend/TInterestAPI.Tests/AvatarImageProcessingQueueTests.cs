using Microsoft.Extensions.Logging;
using SkiaSharp;
using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class AvatarImageProcessingQueueTests
{
    [Fact]
    public async Task Queue_BoundsWaitingWorkAndCompletesEachAcceptedItem()
    {
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var processed = new List<string>();
        var queue = new AvatarImageProcessingQueue(
            capacity: 1,
            workerCount: 1,
            queueWaitTimeout: TimeSpan.FromSeconds(2),
            loggerFactory.CreateLogger<AvatarImageProcessingQueue>(),
            async (input, _, _, _, token) =>
            {
                if (input == "first")
                {
                    firstStarted.TrySetResult();
                    await releaseFirst.Task.WaitAsync(token);
                }
                lock (processed)
                    processed.Add(input);
            });

        await queue.StartAsync(CancellationToken.None);
        using var stopping = new CancellationTokenSource();
        try
        {
            var first = queue.EnqueueAsync("first", "first.webp", false, 8192, CancellationToken.None);
            await firstStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
            var second = queue.EnqueueAsync("second", "second.webp", false, 8192, CancellationToken.None);
            await Task.Yield();
            var third = queue.EnqueueAsync("third", "third.webp", false, 8192, CancellationToken.None);
            await Task.Delay(50);

            Assert.False(third.IsCompleted);

            releaseFirst.TrySetResult();
            Assert.True((await first).Succeeded);
            Assert.True((await second).Succeeded);
            Assert.True((await third).Succeeded);
            Assert.Equal(["first", "second", "third"], processed);
        }
        finally
        {
            releaseFirst.TrySetResult();
            await queue.StopAsync(CancellationToken.None);
            stopping.Cancel();
        }
    }

    [Fact]
    public async Task Queue_ReturnsFailureWhenImageProcessorRejectsInput()
    {
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var queue = new AvatarImageProcessingQueue(
            capacity: 1,
            workerCount: 1,
            queueWaitTimeout: TimeSpan.FromSeconds(2),
            loggerFactory.CreateLogger<AvatarImageProcessingQueue>(),
            (_, _, _, _, _) => Task.FromException(new InvalidDataException("corrupt input")));
        await queue.StartAsync(CancellationToken.None);

        try
        {
            var result = await queue.EnqueueAsync(
                "bad.upload",
                "bad.webp",
                false,
                8192,
                CancellationToken.None);

            Assert.False(result.Succeeded);
            Assert.Equal("Изображение повреждено или не поддерживается", result.Error);
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public async Task Queue_CancelsProcessingWhenRequestIsCanceled()
    {
        using var loggerFactory = LoggerFactory.Create(_ => { });
        var started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var queue = new AvatarImageProcessingQueue(
            capacity: 1,
            workerCount: 1,
            queueWaitTimeout: TimeSpan.FromSeconds(2),
            loggerFactory.CreateLogger<AvatarImageProcessingQueue>(),
            async (_, _, _, _, token) =>
            {
                started.TrySetResult();
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
            });
        await queue.StartAsync(CancellationToken.None);

        try
        {
            using var requestCancellation = new CancellationTokenSource();
            var pending = queue.EnqueueAsync(
                "input",
                "output",
                false,
                8192,
                requestCancellation.Token);
            await started.Task.WaitAsync(TimeSpan.FromSeconds(2));
            requestCancellation.Cancel();

            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        }
        finally
        {
            await queue.StopAsync(CancellationToken.None);
        }
    }

    [Fact]
    public void Queue_RejectsInvalidCapacity()
    {
        using var loggerFactory = LoggerFactory.Create(_ => { });

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new AvatarImageProcessingQueue(
                capacity: 0,
                workerCount: 1,
                queueWaitTimeout: TimeSpan.FromSeconds(2),
                loggerFactory.CreateLogger<AvatarImageProcessingQueue>(),
                (_, _, _, _, _) => Task.CompletedTask));
    }

    [Fact]
    public async Task SkiaProcessor_WritesBoundedWebpOutput()
    {
        var root = Path.Combine(Path.GetTempPath(), $"avatar-queue-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var input = Path.Combine(root, "input.png");
        var output = Path.Combine(root, "output.webp");
        try
        {
            using (var image = new SKBitmap(32, 24))
            using (var canvas = new SKCanvas(image))
            {
                canvas.Clear(SKColors.CornflowerBlue);
                using var data = image.Encode(SKEncodedImageFormat.Png, 100);
                await File.WriteAllBytesAsync(input, data.ToArray());
            }

            await AvatarImageProcessingQueue.ProcessWithSkiaAsync(
                input,
                output,
                isWebp: false,
                maxDimension: 8192,
                CancellationToken.None);

            Assert.True(File.Exists(output));
            using var processed = SKBitmap.Decode(output);
            Assert.NotNull(processed);
            Assert.Equal(32, processed!.Width);
            Assert.Equal(24, processed.Height);
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
