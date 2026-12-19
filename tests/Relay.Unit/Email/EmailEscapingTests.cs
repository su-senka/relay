using System.Reflection;
using System.Text.RegularExpressions;
using Shouldly;
using Relay.Core.Features.Notifications;

namespace Relay.Unit.Email;

public sealed partial class EmailEscapingTests
{
    [Fact]
    public void Rich_DropsScriptsHandlersAndUnsafeUrls_ButKeepsFormatting()
    {
        var html = EmailHtml.Rich(
            "<p onclick=\"x()\">Hello <b>world</b><script>alert(1)</script> <a href=\"javascript:alert(1)\">a</a>" +
            "<a href=\"https://relay.example.com/assignments/1\">ok</a><img src=x onerror=alert(1)></p>");

        html.ShouldContain("<b>world</b>");
        html.ShouldContain("https://relay.example.com/assignments/1");
        html.ShouldNotContain("<script");
        html.ShouldNotContain("onclick");
        html.ShouldNotContain("onerror");
        html.ShouldNotContain("javascript:");
    }

    [Fact]
    public void Rich_IsEmpty_ForNullOrEmpty()
    {
        EmailHtml.Rich(null).ShouldBeEmpty();
        EmailHtml.Rich("").ShouldBeEmpty();
    }

    /// <summary>A new variable dropped into a template unescaped would be an injection hole again.</summary>
    [Fact]
    public void EveryTemplate_Parses_AndEscapesEveryVariable()
    {
        var core = typeof(EmailLinks).Assembly;
        var templates = core.GetManifestResourceNames().Where(n => n.EndsWith(".sbn", StringComparison.Ordinal)).ToList();
        templates.Count.ShouldBeGreaterThan(10);

        foreach (var name in templates)
        {
            using var reader = new StreamReader(core.GetManifestResourceStream(name)!);
            var text = reader.ReadToEnd();

            var parsed = Scriban.Template.Parse(text);
            parsed.HasErrors.ShouldBeFalse($"{name}: {string.Join("; ", parsed.Messages)}");

            foreach (Match m in Output().Matches(text))
            {
                var expr = m.Groups[1].Value.Trim();
                if (expr is "content" || Control().IsMatch(expr))
                    continue;

                (expr.Contains("| html.escape") || expr.Contains("| rich"))
                    .ShouldBeTrue($"{name}: '{{{{ {expr} }}}}' is written out unescaped");
            }
        }
    }

    [GeneratedRegex(@"\{\{(.*?)\}\}", RegexOptions.Singleline)]
    private static partial Regex Output();

    [GeneratedRegex(@"^(if|else|end|for)\b")]
    private static partial Regex Control();
}
