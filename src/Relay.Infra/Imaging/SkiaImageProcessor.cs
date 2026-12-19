using SkiaSharp;
using Relay.Core.Contracts.Imaging;
using Relay.Core.Contracts.Imaging.Exceptions;

namespace Relay.Infra.Imaging;

public sealed class SkiaImageProcessor : IImageProcessor
{
    private const int MaxEdgePixels = 10_000;
    private const long MaxPixels = 40_000_000;

    /// <summary>Decodes at a smaller size when the codec can (JPEG, WebP), keeping the short edge at least the target.</summary>
    private static SKBitmap? DecodeForTarget(SKCodec codec, int width, int height, int edgePixels)
    {
        var scale = Math.Min(1f, (float)edgePixels / Math.Min(width, height));
        if (scale < 1f)
        {
            var scaled = codec.GetScaledDimensions(scale);
            if (scaled.Width > 0 && scaled.Height > 0 && Math.Min(scaled.Width, scaled.Height) >= edgePixels
                && (scaled.Width != width || scaled.Height != height))
            {
                var bitmap = SKBitmap.Decode(codec, codec.Info.WithSize(scaled.Width, scaled.Height));
                if (bitmap is not null)
                    return bitmap;
            }
        }

        return SKBitmap.Decode(codec);
    }

    public byte[] NormalizeToSquareJpeg(byte[] input, int edgePixels, int quality, int minEdgePixels)
    {
        if (input is null || input.Length == 0)
            throw new InvalidImageException("No image data was provided.");

        using var data = SKData.CreateCopy(input);
        using var codec = SKCodec.Create(data);
        if (codec is null)
            throw new InvalidImageException("The uploaded file is not a readable image.");

        // SEC-09: look at the declared dimensions before decoding. A few KB of PNG can declare 40 000 x 40 000 pixels.
        var width = codec.Info.Width;
        var height = codec.Info.Height;
        if (width <= 0 || height <= 0)
            throw new InvalidImageException("The uploaded file is not a readable image.");

        if (width > MaxEdgePixels || height > MaxEdgePixels || (long)width * height > MaxPixels)
            throw new InvalidImageException("The image is too large: at most 10,000 × 10,000 pixels and 40 megapixels.");

        if (Math.Min(width, height) < minEdgePixels)
            throw new ImageTooSmallException(minEdgePixels);

        using var original = DecodeForTarget(codec, width, height, edgePixels);
        if (original is null || original.Width == 0 || original.Height == 0)
            throw new InvalidImageException("The uploaded file is not a readable image.");

        var edge = Math.Min(original.Width, original.Height);

        var srcLeft = (original.Width - edge) / 2f;
        var srcTop = (original.Height - edge) / 2f;
        var srcRect = SKRect.Create(srcLeft, srcTop, edge, edge);
        var destRect = SKRect.Create(0, 0, edgePixels, edgePixels);

        var info = new SKImageInfo(edgePixels, edgePixels, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var surface = SKSurface.Create(info);
        var canvas = surface.Canvas;

        canvas.Clear(SKColors.White);

        using var sourceImage = SKImage.FromBitmap(original);
        var sampling = new SKSamplingOptions(SKCubicResampler.Mitchell);
        canvas.DrawImage(sourceImage, srcRect, destRect, sampling);

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Jpeg, quality);
        if (encoded is null)
            throw new InvalidImageException("The image could not be re-encoded.");

        return encoded.ToArray();
    }
}
