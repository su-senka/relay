using Shouldly;
using Relay.Api.Middleware;

namespace Relay.Unit.Middleware;

public sealed class LogSafeTests
{
    [Theory]
    [InlineData("/wopi/files/1", "/wopi/files/1")]
    [InlineData("/x\r\n[12:00:00 INF] fake entry", "/x[12:00:00 INF] fake entry")]
    [InlineData("/a\nb\rc", "/abc")]
    [InlineData("", "")]
    [InlineData(null, "")]
    public void Line_breaks_are_dropped_and_nothing_else(string? value, string expected)
        => LogSafe.Line(value).ShouldBe(expected);
}
