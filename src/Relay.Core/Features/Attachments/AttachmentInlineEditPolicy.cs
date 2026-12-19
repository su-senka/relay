namespace Relay.Core.Features.Attachments;

public static class AttachmentInlineEditPolicy
{
    public const string UnsupportedInlineEditMessage = "Tento typ souboru nepodporuje inline editaci. Soubor si stahnete a upravte lokalne.";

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
