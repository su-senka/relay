using Ganss.Xss;

namespace Relay.Core.Common.Security;

/// <summary>
/// The one rule for rich text the web editor sends (comments, Description) and for what a mail
/// shows of it: the editor's own tags, links to http, https
/// and mailto only, and text colour as a name (<c>&lt;span data-color="red"&gt;</c>), never a
/// style. The web's DOMPurify config (<c>lib/sanitize.ts</c>) mirrors it.
/// </summary>
public static class RichHtmlPolicy
{
    /// <summary>The colour names the editor offers; anything else is dropped.</summary>
    public static readonly IReadOnlyList<string> TextColors = ["red", "orange", "green", "blue", "violet"];

    /// <summary>
    /// The light-mode hex of each colour, for mail (a mail client has no dark-mode map). A copy of
    /// <c>dataPalette.light</c> in the web's <c>theme/tokens.ts</c>: danger, approaching, done,
    /// info, review. Change both together.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> LightHex = new Dictionary<string, string>
    {
        ["red"] = "#B5302C",
        ["orange"] = "#985402",
        ["green"] = "#1B7B3C",
        ["blue"] = "#1D6AAE",
        ["violet"] = "#764EAF",
    };

    /// <summary>
    /// The kinds of reference a <c>span[data-ref]</c> may carry: an
    /// assignment by its int id, a person by their AD GUID. The web's <c>REF_KINDS</c> is the same list.
    /// </summary>
    public static readonly IReadOnlySet<string> RefKinds = new HashSet<string> { "assignment", "person" };

    /// <summary>Is <paramref name="id"/> a valid <c>data-id</c> for <paramref name="kind"/>?</summary>
    public static bool IsValidRefId(string kind, string? id) => kind switch
    {
        "assignment" => int.TryParse(id, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var n) && n > 0,
        "person" => Guid.TryParse(id, out var g) && g != Guid.Empty,
        _ => false,
    };

    private static readonly HtmlSanitizer Stored = Create(inlineColours: false);

    /// <summary>What is stored: sanitized to the policy, colours kept as names.</summary>
    public static string Sanitize(string? html) => string.IsNullOrEmpty(html) ? string.Empty : Stored.Sanitize(html);

    /// <summary>
    /// A sanitizer for the policy. With <paramref name="inlineColours"/> a colour name becomes an
    /// inline light-mode colour, for mail.
    /// </summary>
    public static HtmlSanitizer Create(bool inlineColours)
    {
        var sanitizer = new HtmlSanitizer();

        sanitizer.AllowedTags.Clear();
        // What Tiptap's StarterKit writes, plus b / i / u that older text and mail carry.
        foreach (var tag in new[]
                 {
                     "p", "br", "strong", "b", "em", "i", "u", "s", "strike", "code", "pre", "blockquote",
                     "h1", "h2", "h3", "h4", "h5", "h6", "hr", "ul", "ol", "li", "a", "span",
                 })
            sanitizer.AllowedTags.Add(tag);

        sanitizer.AllowedAttributes.Clear();
        foreach (var attribute in new[] { "href", "data-color", "start" })
            sanitizer.AllowedAttributes.Add(attribute);
        // References are stored; a mail shows only their text.
        if (!inlineColours)
        {
            sanitizer.AllowedAttributes.Add("data-ref");
            sanitizer.AllowedAttributes.Add("data-id");
        }

        sanitizer.AllowedCssProperties.Clear();
        sanitizer.AllowedAtRules.Clear();
        sanitizer.AllowedClasses.Clear();
        sanitizer.AllowDataAttributes = false;

        sanitizer.AllowedSchemes.Clear();
        foreach (var scheme in new[] { "http", "https", "mailto" })
            sanitizer.AllowedSchemes.Add(scheme);
        sanitizer.UriAttributes.Clear();
        sanitizer.UriAttributes.Add("href");

        sanitizer.PostProcessNode += (_, e) =>
        {
            // Only a span carries a reference.
            if (e.Node is AngleSharp.Dom.IElement { LocalName: not "span" } other)
            {
                other.RemoveAttribute("data-ref");
                other.RemoveAttribute("data-id");
            }

            switch (e.Node)
            {
                // A link opens in a new tab and can't reach back at the app.
                case AngleSharp.Html.Dom.IHtmlAnchorElement a:
                    a.SetAttribute("target", "_blank");
                    a.SetAttribute("rel", "noopener noreferrer");
                    break;
                case AngleSharp.Dom.IElement { LocalName: "span" } span:
                    if (span.GetAttribute("data-ref") is { } kind)
                    {
                        // A span is a reference or a colour, never both: the reference wins.
                        if (RefKinds.Contains(kind) && IsValidRefId(kind, span.GetAttribute("data-id")))
                        {
                            span.RemoveAttribute("data-color");
                            break;
                        }
                        span.RemoveAttribute("data-ref");
                    }
                    span.RemoveAttribute("data-id");
                    var color = span.GetAttribute("data-color");
                    if (color is null)
                        break;
                    if (!LightHex.TryGetValue(color, out var hex))
                        span.RemoveAttribute("data-color");
                    else if (inlineColours)
                    {
                        span.RemoveAttribute("data-color");
                        span.SetAttribute("style", $"color:{hex}");
                    }
                    break;
            }
        };

        return sanitizer;
    }
}
