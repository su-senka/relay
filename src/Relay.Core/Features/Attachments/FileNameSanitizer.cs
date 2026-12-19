using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Relay.Core.Features.Attachments;

public static class FileNameSanitizer
{
    public const int MaxFileNameLength = 128;

    private static readonly Regex UnsafeCharsRegex =
        new(@"[^A-Za-z0-9._\-]", RegexOptions.Compiled);

    private static readonly HashSet<string> ReservedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM0", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT0", "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string Sanitize(string fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("A file name is required.", nameof(fileName));

        if (fileName.Contains('/') || fileName.Contains('\\'))
            throw new ArgumentException("A file name must not contain / or \\.", nameof(fileName));

        var ext = Path.GetExtension(fileName);
        var stem = Path.GetFileNameWithoutExtension(fileName);

        stem = TransliterateDiacritics(stem);
        ext = TransliterateDiacritics(ext);

        stem = UnsafeCharsRegex.Replace(stem.Replace(' ', '_'), "_");

        ext = UnsafeCharsRegex.Replace(ext, "_");

        stem = stem.Trim('.', '_');

        if (string.IsNullOrEmpty(stem))
            throw new ArgumentException(
                $"The file name '{fileName}' contains no valid characters.", nameof(fileName));

        if (ReservedNames.Contains(stem))
            throw new ArgumentException(
                $"The file name '{fileName}' is reserved by the system and cannot be used.",
                nameof(fileName));

        var sanitized = stem + ext;
        if (sanitized.Length > MaxFileNameLength)
        {
            var allowedStemLength = MaxFileNameLength - ext.Length;
            stem = stem[..allowedStemLength];
            sanitized = stem + ext;
        }

        return sanitized;
    }

    public static bool IsSafe(string fileName)
    {
        try
        {
            return Sanitize(fileName) == fileName;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static string TransliterateDiacritics(string input)
    {
        var normalized = input.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);

        foreach (var character in normalized.Where(character => CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark))
        {
            builder.Append(character);
        }

        return builder.ToString().Normalize(NormalizationForm.FormC);
    }
}
