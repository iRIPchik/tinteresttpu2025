using SkiaSharp;

namespace TInterestAPI.Services;

internal static class SkiaImageProcessing
{
    public static (int Width, int Height) Identify(string path)
    {
        using var codec = SKCodec.Create(path)
            ?? throw new InvalidDataException("Image format is not supported.");
        return (codec.Info.Width, codec.Info.Height);
    }

    public static SKBitmap DecodeOriented(string path)
    {
        using var codec = SKCodec.Create(path)
            ?? throw new InvalidDataException("Image format is not supported.");
        using var bitmap = SKBitmap.Decode(path)
            ?? throw new InvalidDataException("Image data is invalid.");

        return ApplyOrientation(bitmap, codec.EncodedOrigin);
    }

    public static SKBitmap Resize(SKBitmap source, int width, int height)
    {
        return source.Resize(
                   new SKImageInfo(width, height, source.ColorType, source.AlphaType),
                   new SKSamplingOptions(SKFilterMode.Linear))
               ?? throw new InvalidDataException("Image resize failed.");
    }

    public static SKBitmap CropAndResize(
        SKBitmap source,
        SKRectI crop,
        int width,
        int height)
    {
        using var cropped = new SKBitmap(crop.Width, crop.Height, source.ColorType, source.AlphaType);
        using (var canvas = new SKCanvas(cropped))
        {
            canvas.DrawBitmap(
                source,
                crop,
                new SKRect(0, 0, crop.Width, crop.Height),
                new SKSamplingOptions(SKFilterMode.Linear));
        }

        return Resize(cropped, width, height);
    }

    public static async Task SaveAsync(
        SKBitmap bitmap,
        string path,
        SKEncodedImageFormat format,
        int quality,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, quality)
            ?? throw new InvalidDataException("Image encoding failed.");
        var encoded = data.ToArray();
        await using var stream = new FileStream(
            path,
            FileMode.Create,
            FileAccess.Write,
            FileShare.None,
            64 * 1024,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        await stream.WriteAsync(encoded.AsMemory(), cancellationToken);
        await stream.FlushAsync(cancellationToken);
    }

    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        if (origin is SKEncodedOrigin.TopLeft or SKEncodedOrigin.Default)
            return source.Copy();

        var swapDimensions = origin is
            SKEncodedOrigin.LeftTop or
            SKEncodedOrigin.RightTop or
            SKEncodedOrigin.RightBottom or
            SKEncodedOrigin.LeftBottom;
        var width = swapDimensions ? source.Height : source.Width;
        var height = swapDimensions ? source.Width : source.Height;
        var result = new SKBitmap(width, height, source.ColorType, source.AlphaType);
        using var canvas = new SKCanvas(result);

        canvas.Save();
        switch (origin)
        {
            case SKEncodedOrigin.TopRight:
                canvas.Scale(-1, 1, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.BottomRight:
                canvas.RotateDegrees(180, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.BottomLeft:
                canvas.Scale(1, -1, width / 2f, height / 2f);
                break;
            case SKEncodedOrigin.LeftTop:
                canvas.RotateDegrees(90);
                canvas.Scale(1, -1);
                break;
            case SKEncodedOrigin.RightTop:
                canvas.RotateDegrees(90);
                canvas.Translate(0, -source.Width);
                break;
            case SKEncodedOrigin.RightBottom:
                canvas.RotateDegrees(90);
                canvas.Scale(-1, 1);
                canvas.Translate(-source.Height, -source.Width);
                break;
            case SKEncodedOrigin.LeftBottom:
                canvas.RotateDegrees(270);
                canvas.Translate(-source.Height, 0);
                break;
        }

        canvas.DrawBitmap(
            source,
            new SKRect(0, 0, source.Width, source.Height),
            new SKRect(0, 0, width, height),
            new SKSamplingOptions(SKFilterMode.Linear));
        canvas.Restore();
        return result;
    }
}
