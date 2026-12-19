namespace Relay.Core.Extensions;

public static class DateTimeExtensions
{
    extension(DateTime date)
    {
        public string ToCustomFormat() => date.ToString("d.M.yyyy");
    }
}
