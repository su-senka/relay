using SkiaSharp;
using Relay.Core.Contracts.Imaging;
using Relay.Core.Contracts.Imaging.Exceptions;

namespace Relay.Infra.Imaging;

public sealed class SkiaImageProcessor : IImageProcessor
{
    public byte[] NormalizeToSquareJpeg(byte[] input, int edgePixels, int quality, int minEdgePixels)
    {
        if (input is null || input.Length == 0)
            throw new InvalidImageException("No image data was provided.");

        using var data = SKData.CreateCopy(input);
        using var codec = SKCodec.Create(data);
        if (codec is null)
            throw new InvalidImageException("The uploaded file is not a readable image.");

        using var original = SKBitmap.Decode(codec);
        if (original is null || original.Width == 0 || original.Height == 0)
            throw new InvalidImageException("The uploaded file is not a readable image.");

        var edge = Math.Min(original.Width, original.Height);

        if (edge < minEdgePixels)
            throw new ImageTooSmallException(minEdgePixels);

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
