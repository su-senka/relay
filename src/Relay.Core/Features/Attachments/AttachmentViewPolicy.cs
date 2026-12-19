namespace Relay.Core.Features.Attachments;

/// <summary>
/// How an attachment can be shown read-only in the web:
/// PDF, images and plain text by the browser itself, anything Collabora's discovery lists in
/// Collabora read-only, the rest only downloaded.
/// </summary>
public static class AttachmentViewPolicy
{
    public const string Native = "native";
    public const string Collabora = "collabora";

    public const string UnsupportedViewMessage = "This file type can't be shown in the browser. Download it instead.";

    private static readonly HashSet<string> NativeExtensions =
        new(StringComparer.OrdinalIgnoreCase) { ".pdf", ".png", ".jpg", ".jpeg", ".gif", ".webp", ".txt" };

    public static bool IsNativeViewable(string fileName)
        => NativeExtensions.Contains(Path.GetExtension(fileName));
}
