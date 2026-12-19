using System.Text;

namespace Relay.Core.Extensions;

public static class StringExtensions
{
    public static string SeparateCodeForView(this string? code)
    {
        if (code is not { Length: > 2 })
            return code ?? "";

        // Codes are stored already grouped ("1000 26 183"); regrouping them doubles the spaces.
        if (code.Any(char.IsWhiteSpace))
            return code.Trim();

        var yearPart = ExtractYear(code);
        var triplets = GroupTriplets(code[2..]);

        return $"{yearPart}{triplets}";
    }

    private static string ExtractYear(string code) => string.Concat(code.AsSpan(0, 2), " ");

    private static string GroupTriplets(string input)
    {
        var stringBuilder = new StringBuilder();

        for (var i = 0; i < input.Length; i++)
        {
            if (i > 0 && i % 3 == 0)
                stringBuilder.Append(' ');
            stringBuilder.Append(input[i]);
        }

        return stringBuilder.ToString();
    }
}
