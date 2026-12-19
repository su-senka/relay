using Ganss.Xss;
using PreMailer.Net;
using Relay.Core.Common.Security;

namespace Relay.Core.Features.Notifications;

/// <summary>
/// What goes into a mail template as markup. Plain values (names, codes) are escaped in the template
/// with <c>html.escape</c>; rich text the web editor produces (comments, descriptions, notes) passes
/// through here, which keeps ordinary formatting and drops scripts, event handlers and unsafe URLs.
/// </summary>
public static class EmailHtml
{
    // The stored-text policy (RichHtmlPolicy), with colour names written out as the light-mode hex:
    // a mail client has no dark-mode map. Links keep rel="noopener noreferrer".
    private static readonly HtmlSanitizer Sanitizer = RichHtmlPolicy.Create(inlineColours: true);

    public static string Rich(string? html) => string.IsNullOrEmpty(html) ? string.Empty : Sanitizer.Sanitize(html);

    /// <summary>
    /// Copies the layout's class rules onto each element. Classic Outlook (Word) ignores most of a
    /// <c>&lt;style&gt;</c> block; the block stays for clients that read it (the phone query). Styles
    /// written on an element win over the class rules, as they would in a browser.
    /// </summary>
    public static string Inline(string document) =>
        PreMailer.Net.PreMailer.MoveCssInline(document, removeStyleElements: false, preserveMediaQueries: true).Html;
}
