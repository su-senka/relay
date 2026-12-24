using System.Net;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Wopi;

namespace Relay.Api.Middleware;

public class WopiIpAllowlistMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<WopiIpAllowlistMiddleware> _logger;
    private readonly IPNetwork[] _allowedRanges;

    public WopiIpAllowlistMiddleware(
        RequestDelegate next,
        IOptions<WopiOptions> options,
        ILogger<WopiIpAllowlistMiddleware> logger)
    {
        _next = next;
        _logger = logger;
        _allowedRanges = options.Value.AllowedIpRanges
            .Where(range => !string.IsNullOrWhiteSpace(range))
            .Select(range => IPNetwork.Parse(range.Trim()))
            .ToArray();
    }

    public async Task InvokeAsync(HttpContext context)
    {
        if (_allowedRanges.Length == 0)
        {
            await _next(context);
            return;
        }

        var remote = context.Connection.RemoteIpAddress;

        var candidate = remote is { IsIPv4MappedToIPv6: true } ? remote.MapToIPv4() : remote;

        if (candidate is null || !_allowedRanges.Any(range => range.Contains(candidate)))
        {
            _logger.LogWarning(
                "WOPI request to {Path} from {RemoteIp} blocked by Wopi:AllowedIpRanges",
                LogSafe.Line(context.Request.Path.Value), remote);

            context.Response.StatusCode = StatusCodes.Status403Forbidden;
            return;
        }

        await _next(context);
    }
}
