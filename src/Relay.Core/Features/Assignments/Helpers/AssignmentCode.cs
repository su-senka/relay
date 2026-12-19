namespace Relay.Core.Features.Assignments.Helpers;

public static class AssignmentCode
{
    public static string CarryToYear(string code, int newYear)
    {
        var parts = code.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 2)
            throw new ArgumentException($"Assignment code '{code}' has no year segment to carry.", nameof(code));

        // Only the year segment moves; the remaining path is kept verbatim so a transferred
        // subtree keeps its numbering. Two digits, so 2100 wraps to "00".
        parts[1] = (((newYear % 100) + 100) % 100).ToString("D2");
        return string.Join(' ', parts);
    }

    /// <summary>The code without its last segment: "5 27 013 001" → "5 27 013".</summary>
    public static string Parent(string code)
    {
        var at = code.TrimEnd().LastIndexOf(' ');
        if (at <= 0)
            throw new ArgumentException($"Assignment code '{code}' has no parent segment.", nameof(code));
        return code[..at];
    }

    /// <summary>The last segment's number: "5 27 013 001" → 1.</summary>
    public static int LastNumber(string code)
    {
        var last = code.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1];
        if (!int.TryParse(last, out var number))
            throw new ArgumentException($"Assignment code '{code}' does not end in a number.", nameof(code));
        return number;
    }

    /// <summary>Number <paramref name="number"/> under <paramref name="parentCode"/>, three digits as generated.</summary>
    public static string Under(string parentCode, int number) => $"{parentCode} {number:D3}";

    public static short PrimaryNumber(string code)
    {
        var parts = code.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !short.TryParse(parts[2], out var number))
            throw new ArgumentException($"Assignment code '{code}' has no primary number.", nameof(code));

        return number;
    }
}
