using Shouldly;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Email;

public sealed class EmailLinksTests
{
    [Theory]
    [InlineData("https://relay.example.com", 7, "https://relay.example.com/assignments/7")]
    [InlineData("https://relay.example.com/", 7, "https://relay.example.com/assignments/7")]
    [InlineData("http://localhost:8090", 1, "http://localhost:8090/assignments/1")]
    [InlineData("relay.example.com", 7, "https://relay.example.com/assignments/7")]
    [InlineData("  https://relay.example.com  ", 7, "https://relay.example.com/assignments/7")]
    public void AssignmentUrl_BuildsAnAbsoluteLink(string baseUrl, int id, string expected)
    {
        EmailLinks.AssignmentUrl(baseUrl, id).ShouldBe(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void AssignmentUrl_IsEmpty_WhenNoAddressIsConfigured(string? baseUrl)
    {
        EmailLinks.AssignmentUrl(baseUrl, 1).ShouldBeEmpty();
    }
}
