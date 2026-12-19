namespace Relay.Core.Features.Profile;

public class ProfilePhotoOptions
{
    public const string SectionName = "ProfilePhoto";

    public int MaxUploadBytes { get; set; } = 5 * 1024 * 1024;

    public int EdgePixels { get; set; } = 256;

    public int MinEdgePixels { get; set; } = 32;

    public int JpegQuality { get; set; } = 85;

    public static int ToDisplayMegabytes(int bytes) => bytes / (1024 * 1024);
}
