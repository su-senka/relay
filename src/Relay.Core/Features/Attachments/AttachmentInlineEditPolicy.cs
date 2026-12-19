namespace Relay.Core.Features.Attachments;

public static class AttachmentInlineEditPolicy
{
    public const string UnsupportedInlineEditMessage = "This file type can't be edited online. Download it and edit it locally.";

    private static readonly HashSet<string> InlineEditableExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".doc",
            ".docx",
            ".xls",
            ".xlsx",
            ".ppt",
            ".pptx"
        };

    private static readonly HashSet<string> OfficeFamilyExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".doc",
            ".docx",
            ".xls",
            ".xlsx",
            ".ppt",
            ".pptx"
        };

    public static bool IsInlineEditable(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return !string.IsNullOrWhiteSpace(extension) && InlineEditableExtensions.Contains(extension);
    }

    public static bool IsOfficeFamily(string fileName)
    {
        var extension = Path.GetExtension(fileName);
        return !string.IsNullOrWhiteSpace(extension) && OfficeFamilyExtensions.Contains(extension);
    }
}
