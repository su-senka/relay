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

    public static short PrimaryNumber(string code)
    {
        var parts = code.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || !short.TryParse(parts[2], out var number))
            throw new ArgumentException($"Assignment code '{code}' has no primary number.", nameof(code));

        return number;
    }
}
