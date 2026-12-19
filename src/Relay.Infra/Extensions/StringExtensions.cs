namespace Relay.Infra.Extensions;

public static class StringExtensions
{
    public static string PrepareForComparison(this string value) => value.Trim().ToLower().Replace(" ", string.Empty);
}
