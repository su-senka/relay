namespace Relay.Web.Middleware;

public sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-CSRF";

    public async Task InvokeAsync(HttpContext context)
    {
        if (context.Request.Path.StartsWithSegments("/api")
            && context.Request.Headers[HeaderName] != "1")
        {
            context.Response.StatusCode = StatusCodes.Status400BadRequest;
            await context.Response.WriteAsJsonAsync(new { error = $"Missing required '{HeaderName}' header." });
            return;
        }

        // The Hangfire dashboard is proxied without an antiforgery check of its own, and SameSite=Lax does not
        // stop a POST from another *.example.com host (same-site). State-changing requests must be same-origin.
        if (context.Request.Path.StartsWithSegments("/hangfire")
            && !IsSafeMethod(context.Request.Method)
            && !IsSameOrigin(context.Request))
        {
            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            await context.Response.WriteAsJsonAsync(new { error = "Cross-origin request refused." });
            return;
        }

        await next(context);
    }

    private static bool IsSafeMethod(string method)
        => HttpMethods.IsGet(method) || HttpMethods.IsHead(method) || HttpMethods.IsOptions(method);

    private static bool IsSameOrigin(HttpRequest request)
    {
        var fetchSite = request.Headers["Sec-Fetch-Site"].ToString();
        if (fetchSite.Length > 0)
            return fetchSite == "same-origin";

        // Old browsers send no Sec-Fetch-Site: fall back to the Origin header.
        var origin = request.Headers.Origin.ToString();
        return origin.Length > 0
            && string.Equals(origin, $"{request.Scheme}://{request.Host}", StringComparison.OrdinalIgnoreCase);
    }
}
