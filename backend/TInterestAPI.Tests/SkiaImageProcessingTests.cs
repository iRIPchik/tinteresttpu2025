using SkiaSharp;
using TInterestAPI.Services;
using Xunit;

namespace TInterestAPI.Tests;

public sealed class SkiaImageProcessingTests
{
    [Fact]
    public void CropAndResize_PreservesRequestedOutputDimensions()
    {
        using var source = new SKBitmap(80, 40);
        using var canvas = new SKCanvas(source);
        canvas.Clear(SKColors.DarkSeaGreen);

        using var result = SkiaImageProcessing.CropAndResize(
            source,
            new SKRectI(20, 0, 60, 40),
            width: 24,
            height: 24);

        Assert.Equal(24, result.Width);
        Assert.Equal(24, result.Height);
    }

    [Fact]
    public async Task Processor_RejectsImagesAboveConfiguredDimension()
    {
        var root = Path.Combine(Path.GetTempPath(), $"skia-image-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        var input = Path.Combine(root, "input.png");
        var output = Path.Combine(root, "output.webp");
        try
        {
            using (var image = new SKBitmap(64, 32))
            using (var data = image.Encode(SKEncodedImageFormat.Png, 100))
                await File.WriteAllBytesAsync(input, data.ToArray());

            await Assert.ThrowsAsync<InvalidDataException>(() =>
                AvatarImageProcessingQueue.ProcessWithSkiaAsync(
                    input,
                    output,
                    isWebp: false,
                    maxDimension: 32,
                    CancellationToken.None));
        }
        finally
        {
            if (Directory.Exists(root))
                Directory.Delete(root, recursive: true);
        }
    }
}
