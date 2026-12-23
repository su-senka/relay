namespace Relay.Web.Middleware;

/// <summary>
/// Browser hardening headers for everything Relay.Web sends (SPA files, BFF endpoints, proxied /api and /hangfire).
/// The Content-Security-Policy is sent on HTML responses only; the Hangfire dashboard uses inline script, so it
/// gets only <c>frame-ancestors 'none'</c>.
/// </summary>
/// <param name="devServer">Development, where the Vite dev server's index.html carries an inline script (the React
/// refresh preamble): inline scripts are allowed, or the app never boots.</param>
public sealed class SecurityHeadersMiddleware(RequestDelegate next, string? collaboraOrigin, bool devServer = false)
{
    public const string ConfigKey = "Security:CollaboraOrigin";

    /// <summary>The Collabora host the browser reaches (no scheme), when <see cref="ConfigKey"/> isn't set.</summary>
    public const string CollaboraHostEnvKey = "COLLABORA_HOST";

    private const string FrameAncestorsOnly = "frame-ancestors 'none'";

    private readonly string _csp = BuildPolicy(collaboraOrigin, devServer);

    /// <summary>The origin the editor iframe and form post go to: the explicit key, else https://$COLLABORA_HOST.</summary>
    public static string? ResolveCollaboraOrigin(IConfiguration configuration)
    {
        var configured = configuration[ConfigKey];
        if (string.IsNullOrWhiteSpace(configured))
        {
            var host = configuration[CollaboraHostEnvKey];
            configured = string.IsNullOrWhiteSpace(host) ? null : $"https://{host.Trim()}";
        }

        return configured is not null
               && Uri.TryCreate(configured.Trim(), UriKind.Absolute, out var uri)
               && (uri.Scheme is "http" or "https")
            ? uri.GetLeftPart(UriPartial.Authority)
            : null;
    }

    public static string BuildPolicy(string? collaboraOrigin, bool devServer = false)
    {
        // No blob: in frame-src: a blob frame inherits this policy, and object-src 'none' then blocks Chrome's PDF viewer,
        // so PDFs (the manual, the attachment preview) are framed from same-origin URLs instead.
        var collabora = string.IsNullOrEmpty(collaboraOrigin) ? "" : $" {collaboraOrigin}";
        var scripts = devServer ? "'self' 'unsafe-inline'" : "'self'";
        return $"default-src 'self'; script-src {scripts}; style-src 'self' 'unsafe-inline'; "
               + "img-src 'self' data: blob:; font-src 'self' data:; connect-src 'self'; "
               + $"frame-src 'self'{collabora}; form-action 'self'{collabora}; "
               + "frame-ancestors 'none'; base-uri 'self'; object-src 'none'";
    }

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(() =>
        {
            var headers = context.Response.Headers;
            headers.XContentTypeOptions = "nosniff";
            headers["Referrer-Policy"] = "same-origin";

            if (context.Request.Path.StartsWithSegments("/hangfire"))
                headers.ContentSecurityPolicy = FrameAncestorsOnly;
            else if (context.Response.ContentType?.StartsWith("text/html", StringComparison.OrdinalIgnoreCase) == true)
                headers.ContentSecurityPolicy = _csp;

            return Task.CompletedTask;
        });

        return next(context);
    }
}
