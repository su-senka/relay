using System.Text.Json;
using System.Text.RegularExpressions;

namespace Relay.Core.Contracts.Email;

/// <summary>
/// Reads an allow-list from an uploaded JSON document: an array of strings, or an object with an
/// "allowList" array. Entries are full addresses ("jan.novak@example.com") or whole domains ("@example.com").
/// </summary>
public static partial class AllowListParser
{
    public const int MaxBytes = 1_048_576;
    public const int MaxEntries = 10_000;
    private const int MaxReportedErrors = 5;

    public sealed record Result(List<string> Entries, List<string> Errors)
    {
        public bool IsValid => Errors.Count == 0;
    }

    public static Result Parse(ReadOnlySpan<byte> json)
    {
        var errors = new List<string>();

        if (json.Length > MaxBytes)
            return Fail("The file is too large (at most 1 MB).");

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(json.ToArray(), new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        }
        catch (JsonException e)
        {
            return Fail($"The file isn't valid JSON: {e.Message}");
        }

        using (document)
        {
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                if (!root.TryGetProperty("allowList", out root))
                    return Fail("The object must have an \"allowList\" array.");
            }

            if (root.ValueKind != JsonValueKind.Array)
                return Fail("Expected an array of strings or an object with an \"allowList\" array.");

            if (root.GetArrayLength() > MaxEntries)
                return Fail($"The list has too many entries (at most {MaxEntries}).");

            var entries = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var index = 0;
            var invalid = 0;

            foreach (var item in root.EnumerateArray())
            {
                index++;
                var value = item.ValueKind == JsonValueKind.String ? item.GetString()!.Trim() : null;

                if (value is null || !IsEntry(value))
                {
                    invalid++;
                    if (invalid <= MaxReportedErrors)
                    {
                        var shown = value is null ? item.ToString() : value;
                        errors.Add($"Entry {index} is neither an email address nor a domain (@example.com): {Truncate(shown)}");
                    }
                    continue;
                }

                if (seen.Add(value))
                    entries.Add(value);
            }

            if (invalid > MaxReportedErrors)
                errors.Add($"…and {invalid - MaxReportedErrors} more invalid entries.");

            return new Result(entries, errors);
        }

        Result Fail(string message)
        {
            errors.Add(message);
            return new Result([], errors);
        }
    }

    private static bool IsEntry(string value) =>
        value.Length <= 254 && (AddressPattern().IsMatch(value) || DomainPattern().IsMatch(value));

    private static string Truncate(string value) => value.Length <= 40 ? value : value[..40] + "…";

    [GeneratedRegex(@"^[^@\s,;<>]+@[^@\s,;<>]+\.[^@\s,;<>]+$")]
    private static partial Regex AddressPattern();

    [GeneratedRegex(@"^@[^@\s,;<>]+\.[^@\s,;<>]+$")]
    private static partial Regex DomainPattern();
}
