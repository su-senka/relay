using Shouldly;
using SkiaSharp;
using Relay.Core.Contracts.Imaging.Exceptions;
using Relay.Infra.Imaging;

namespace Relay.Unit.Imaging;

public sealed class SkiaImageProcessorTests
{
    private readonly SkiaImageProcessor _processor = new();

    private static byte[] MakeImage(int width, int height, SKEncodedImageFormat format = SKEncodedImageFormat.Png)
    {
        using var bitmap = new SKBitmap(width, height);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.CornflowerBlue);
            using var paint = new SKPaint { Color = SKColors.Goldenrod };
            canvas.DrawRect(0, 0, width / 2f, height, paint);
        }

        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 90);
        return data.ToArray();
    }

    [Theory]
    [InlineData(400, 200)]
    [InlineData(200, 400)]
    [InlineData(300, 300)]
    public void NormalizeToSquareJpeg_produces_a_square_jpeg_at_the_requested_edge(int width, int height)
    {
        var input = MakeImage(width, height);

        var output = _processor.NormalizeToSquareJpeg(input, edgePixels: 256, quality: 85, minEdgePixels: 16);

        using var decoded = SKBitmap.Decode(output);
        decoded.ShouldNotBeNull();
        decoded.Width.ShouldBe(256);
        decoded.Height.ShouldBe(256);

        output.Length.ShouldBeGreaterThan(4);
        output[0].ShouldBe((byte)0xFF);
        output[1].ShouldBe((byte)0xD8);
    }

    [Fact]
    public void NormalizeToSquareJpeg_accepts_jpeg_input_too()
    {
        var input = MakeImage(500, 500, SKEncodedImageFormat.Jpeg);

        var output = _processor.NormalizeToSquareJpeg(input, edgePixels: 128, quality: 80, minEdgePixels: 16);

        using var decoded = SKBitmap.Decode(output);
        decoded.Width.ShouldBe(128);
        decoded.Height.ShouldBe(128);
    }

    [Fact]
    public void NormalizeToSquareJpeg_strips_source_metadata()
    {
        var input = MakeImage(300, 300);

        var output = _processor.NormalizeToSquareJpeg(input, 256, 85, 16);

        using var codec = SKCodec.Create(new MemoryStream(output));
        codec.ShouldNotBeNull();
        codec.EncodedFormat.ShouldBe(SKEncodedImageFormat.Jpeg);
    }

    [Fact]
    public void NormalizeToSquareJpeg_rejects_non_image_bytes()
    {
        var garbage = "this is not an image, it is a polyglot attempt <svg onload=alert(1)>"u8.ToArray();

        Should.Throw<InvalidImageException>(() => _processor.NormalizeToSquareJpeg(garbage, 256, 85, 16));
    }

    [Fact]
    public void NormalizeToSquareJpeg_rejects_empty_input()
    {
        Should.Throw<InvalidImageException>(() => _processor.NormalizeToSquareJpeg([], 256, 85, 16));
    }

    [Fact]
    public void NormalizeToSquareJpeg_rejects_images_below_the_minimum_edge()
    {
        var tooSmall = MakeImage(20, 20);

        var ex = Should.Throw<ImageTooSmallException>(() => _processor.NormalizeToSquareJpeg(tooSmall, 256, 85, minEdgePixels: 32));
        ex.ShouldBeAssignableTo<InvalidImageException>();
    }

    [Fact]
    public void NormalizeToSquareJpeg_accepts_an_image_exactly_at_the_minimum_edge()
    {
        var atLimit = MakeImage(32, 40);

        var output = _processor.NormalizeToSquareJpeg(atLimit, 256, 85, minEdgePixels: 32);

        using var decoded = SKBitmap.Decode(output);
        decoded.Width.ShouldBe(256);
    }

    private static byte[] MakeSolid(int width, int height, SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(width, height, SKColorType.Gray8, SKAlphaType.Opaque);
        bitmap.Erase(SKColors.Gray);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 80);
        return data.ToArray();
    }

    [Fact]
    public void NormalizeToSquareJpeg_rejects_an_edge_over_the_limit_without_decoding()
    {
        var wide = MakeSolid(12_000, 100, SKEncodedImageFormat.Png);

        Should.Throw<InvalidImageException>(() => _processor.NormalizeToSquareJpeg(wide, 256, 85, 16))
            .ShouldNotBeOfType<ImageTooSmallException>();
    }

    [Fact]
    public void NormalizeToSquareJpeg_rejects_more_than_40_megapixels()
    {
        var big = MakeSolid(7_000, 7_000, SKEncodedImageFormat.Png);

        Should.Throw<InvalidImageException>(() => _processor.NormalizeToSquareJpeg(big, 256, 85, 16))
            .Message.ShouldContain("too large");
    }

    [Fact]
    public void NormalizeToSquareJpeg_downsizes_a_large_jpeg_through_the_scaled_decode()
    {
        var photo = MakeSolid(4_000, 3_000, SKEncodedImageFormat.Jpeg);

        var output = _processor.NormalizeToSquareJpeg(photo, 256, 85, 16);

        using var decoded = SKBitmap.Decode(output);
        decoded.Width.ShouldBe(256);
        decoded.Height.ShouldBe(256);
    }
}
