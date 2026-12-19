using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Security;

/// <summary>The rich-text rule for comments and Description, and its mail form.</summary>
public sealed class RichHtmlPolicyTests
{
    [Theory]
    [InlineData("javascript:alert(1)")]
    [InlineData("data:text/html,<script>alert(1)</script>")]
    [InlineData("ftp://example.com/x")]
    public void A_link_to_anything_but_http_https_or_mailto_loses_its_href(string href)
        => RichHtmlPolicy.Sanitize($"<p><a href=\"{href}\">x</a></p>").ShouldNotContain("href");

    [Theory]
    [InlineData("https://relay.example.com/assignments/1")]
    [InlineData("http://intranet/a")]
    [InlineData("mailto:sam@example.com")]
    public void Http_https_and_mailto_links_stay_and_open_safely(string href)
    {
        var html = RichHtmlPolicy.Sanitize($"<p><a href=\"{href}\">x</a></p>");

        html.ShouldContain($"href=\"{href}\"");
        html.ShouldContain("target=\"_blank\"");
        html.ShouldContain("rel=\"noopener noreferrer\"");
    }

    [Fact]
    public void Styles_classes_and_other_attributes_are_dropped()
    {
        var html = RichHtmlPolicy.Sanitize(
            "<p style=\"color:red;position:fixed\" class=\"x\" onclick=\"x()\">a <span style=\"background:url(x)\">b</span></p>");

        html.ShouldBe("<p>a <span>b</span></p>");
    }

    [Fact]
    public void A_known_colour_name_stays_and_an_unknown_one_goes()
    {
        RichHtmlPolicy.Sanitize("<p><span data-color=\"red\">a</span></p>").ShouldBe("<p><span data-color=\"red\">a</span></p>");
        RichHtmlPolicy.Sanitize("<p><span data-color=\"pink\">a</span></p>").ShouldBe("<p><span>a</span></p>");
    }

    [Fact]
    public void The_editors_formatting_survives()
    {
        const string html = "<p><strong>a</strong> <em>b</em> <s>c</s> <code>d</code></p><ul><li><p>e</p></li></ul><ol start=\"3\"><li><p>f</p></li></ol>";
        RichHtmlPolicy.Sanitize(html).ShouldBe(html);
    }

    [Fact]
    public void Mail_writes_a_colour_name_out_as_the_light_mode_hex()
    {
        var html = EmailHtml.Rich("<p><span data-color=\"blue\">a</span> <a href=\"https://x.cz\">b</a></p>");

        html.ShouldContain("<span style=\"color:#1D6AAE\">a</span>");
        html.ShouldNotContain("data-color");
        html.ShouldContain("rel=\"noopener noreferrer\"");
    }

    // references.

    [Theory]
    [InlineData("assignment", "123")]
    [InlineData("person", "7c9e6679-7425-40de-944b-e07fc1f90ae7")]
    public void A_valid_reference_is_kept(string kind, string id)
        => RichHtmlPolicy.Sanitize($"<p><span data-ref=\"{kind}\" data-id=\"{id}\">x</span></p>")
            .ShouldBe($"<p><span data-ref=\"{kind}\" data-id=\"{id}\">x</span></p>");

    [Theory]
    [InlineData("department", "5")]
    [InlineData("assignment", "abc")]
    [InlineData("assignment", "0")]
    [InlineData("assignment", "-3")]
    [InlineData("person", "00000000-0000-0000-0000-000000000000")]
    [InlineData("person", "42")]
    public void An_invalid_reference_loses_both_attributes_and_keeps_its_text(string kind, string id)
        => RichHtmlPolicy.Sanitize($"<p><span data-ref=\"{kind}\" data-id=\"{id}\">#x</span></p>")
            .ShouldBe("<p><span>#x</span></p>");

    [Fact]
    public void Only_a_span_carries_a_reference()
        => RichHtmlPolicy.Sanitize("<p data-ref=\"assignment\" data-id=\"5\"><a href=\"https://x.cz\" data-ref=\"assignment\" data-id=\"5\">x</a></p>")
            .ShouldNotContain("data-");

    [Fact]
    public void A_stray_data_id_without_a_kind_is_dropped()
        => RichHtmlPolicy.Sanitize("<p><span data-id=\"5\">x</span></p>").ShouldBe("<p><span>x</span></p>");

    [Fact]
    public void A_reference_with_a_colour_keeps_only_the_reference()
        => RichHtmlPolicy.Sanitize("<p><span data-ref=\"assignment\" data-id=\"7\" data-color=\"red\">#x</span></p>")
            .ShouldBe("<p><span data-ref=\"assignment\" data-id=\"7\">#x</span></p>");

    [Fact]
    public void Mail_keeps_the_text_of_a_reference_but_not_the_reference()
    {
        var html = RichHtmlPolicy.Create(inlineColours: true)
            .Sanitize("<p><span data-ref=\"person\" data-id=\"7c9e6679-7425-40de-944b-e07fc1f90ae7\">@Sam Carter</span></p>");

        html.ShouldContain("@Sam Carter");
        html.ShouldNotContain("data-ref");
        html.ShouldNotContain("data-id");
    }
}
