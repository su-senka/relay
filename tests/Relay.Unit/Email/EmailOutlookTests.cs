using Scriban;
using Scriban.Runtime;
using Shouldly;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Email;

/// <summary>
/// Classic Outlook (Word) styles an element only from its own attributes, so every mail leaves with
/// the layout's class rules written onto the elements.
/// </summary>
public sealed class EmailOutlookTests
{
    private static string Mail(string content)
    {
        var core = typeof(EmailHtml).Assembly;
        var name = core.GetManifestResourceNames().Single(n => n.EndsWith("._Layout.sbn", StringComparison.Ordinal));
        using var reader = new StreamReader(core.GetManifestResourceStream(name)!);

        var model = new ScriptObject { ["content"] = content, ["assignment_uri"] = "https://tt.test/assignments/1" };
        var context = new TemplateContext();
        context.PushGlobal(model);
        return EmailHtml.Inline(Template.Parse(reader.ReadToEnd()).Render(context));
    }

    [Fact]
    public void User_rich_text_gets_the_layout_styles_on_each_element()
    {
        var html = Mail(EmailHtml.Rich("<p>Hello <a href=\"https://x.test\">link</a></p><ul><li>one</li></ul>"));

        html.ShouldContain("<p style=\"font-family: 'Segoe UI', -apple-system,");
        html.ShouldMatch("<p style=\"[^\"]*margin: 0 0 12px 0");
        html.ShouldMatch("<a href=\"https://x.test\"[^>]*style=\"color: #1c1c1c;text-decoration: underline\"");
        // Word ignores padding on a list; the indent is a margin.
        html.ShouldContain("<ul style=\"margin: 0 0 12px 20px;padding: 0\">");
    }

    [Fact]
    public void A_style_written_on_the_element_wins_over_the_class_rule()
    {
        var html = Mail("<p style=\"margin: 0\">x</p>");

        html.ShouldMatch("<p style=\"[^\"]*margin: 0\">x</p>");
        html.ShouldNotMatch("<p style=\"[^\"]*12px[^\"]*\">x</p>");
    }

    [Fact]
    public void The_phone_query_and_the_Outlook_only_frame_survive()
    {
        var html = Mail("<p>x</p>");

        html.ShouldContain("@media only screen and (max-width: 620px)");
        html.ShouldContain("<!--[if mso]><table role=\"presentation\" align=\"center\" width=\"600\"");
        html.ShouldContain("<!--[if mso]></td></tr></table><![endif]-->");
        html.ShouldContain("<o:PixelsPerInch>96</o:PixelsPerInch>");
        // Size attributes stay plain numbers, which Word reads; the inliner writes "600px" from CSS.
        html.ShouldContain("class=\"container\" width=\"600\"");
        html.ShouldContain("<td height=\"20\"");
    }
}
