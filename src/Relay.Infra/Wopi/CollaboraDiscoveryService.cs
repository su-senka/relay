using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Wopi;

namespace Relay.Infra.Wopi;

public partial class CollaboraDiscoveryService(
    HttpClient httpClient,
    IOptions<WopiOptions> options,
    IMemoryCache cache,
    ILogger<CollaboraDiscoveryService> logger) : IWopiEditorUrlResolver
{
    private const string CacheKey = "wopi-discovery-edit-actions";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex UrlSrcPlaceholders();

    public async Task<string?> GetEditUrlAsync(string extension, CancellationToken cancellationToken = default)
    {
        var normalized = extension.TrimStart('.').ToLowerInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
            return null;

        var actions = await cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await FetchEditActionsAsync(cancellationToken);
        });

        return actions is not null && actions.TryGetValue(normalized, out var urlSrc) ? urlSrc : null;
    }

    private async Task<Dictionary<string, string>> FetchEditActionsAsync(CancellationToken cancellationToken)
    {
        var baseUrl = options.Value.CollaboraBaseUrl.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Wopi:CollaboraBaseUrl must be configured to resolve editor URLs.");

        var endpoint = $"{baseUrl}/hosting/discovery";
        logger.LogDebug("Fetching WOPI discovery from {Endpoint}", endpoint);

        await using var stream = await httpClient.GetStreamAsync(endpoint, cancellationToken);
        var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);

        var actions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var action in document.Descendants("action"))
        {
            var name = action.Attribute("name")?.Value;
            var ext = action.Attribute("ext")?.Value;
            var urlSrc = action.Attribute("urlsrc")?.Value;

            if (!string.Equals(name, "edit", StringComparison.OrdinalIgnoreCase))
                continue;

            if (string.IsNullOrWhiteSpace(ext) || string.IsNullOrWhiteSpace(urlSrc))
                continue;

            actions.TryAdd(ext, UrlSrcPlaceholders().Replace(urlSrc, string.Empty));
        }

        logger.LogInformation("WOPI discovery loaded: {Count} editable file types", actions.Count);
        return actions;
    }
}
