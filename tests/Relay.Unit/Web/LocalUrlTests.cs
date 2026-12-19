using Shouldly;
using Relay.Web.Extensions;

namespace Relay.Unit.Web;

public sealed class LocalUrlTests
{
    [Theory]
    [InlineData("/x")]
    [InlineData("/")]
    [InlineData("/tasks/1?a=b")]
    public void LocalPaths_Accepted(string url) => EndpointsBuilderExtensions.IsLocalUrl(url).ShouldBeTrue();

    [Theory]
    [InlineData("//e")]
    [InlineData("/\\e")]
    [InlineData("/\t/e")]
    [InlineData("/\n/e")]
    [InlineData("/\r/e")]
    [InlineData("/\u007f/e")]
    [InlineData("http://e")]
    [InlineData("")]
    [InlineData(null)]
    public void Others_Refused(string? url) => EndpointsBuilderExtensions.IsLocalUrl(url).ShouldBeFalse();
}
