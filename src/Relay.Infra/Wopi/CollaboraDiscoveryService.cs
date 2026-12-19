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
    private const string CacheKey = "wopi-discovery-actions";
    private static readonly TimeSpan CacheDuration = TimeSpan.FromHours(1);

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex UrlSrcPlaceholders();

    private sealed record DiscoveryActions(Dictionary<string, string> Edit, Dictionary<string, string> View);

    public async Task<string?> GetEditUrlAsync(string extension, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(extension);
        if (normalized is null)
            return null;

        var actions = await GetActionsAsync(cancellationToken);
        return actions.Edit.TryGetValue(normalized, out var urlSrc) ? urlSrc : null;
    }

    public async Task<string?> GetViewUrlAsync(string extension, CancellationToken cancellationToken = default)
    {
        var normalized = Normalize(extension);
        if (normalized is null)
            return null;

        var actions = await GetActionsAsync(cancellationToken);
        return actions.View.TryGetValue(normalized, out var view) ? view
            : actions.Edit.TryGetValue(normalized, out var edit) ? edit
            : null;
    }

    private static string? Normalize(string extension)
    {
        var normalized = extension.TrimStart('.').ToLowerInvariant();
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    private async Task<DiscoveryActions> GetActionsAsync(CancellationToken cancellationToken)
        => (await cache.GetOrCreateAsync(CacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheDuration;
            return await FetchActionsAsync(cancellationToken);
        }))!;

    private async Task<DiscoveryActions> FetchActionsAsync(CancellationToken cancellationToken)
    {
        var baseUrl = options.Value.CollaboraBaseUrl.TrimEnd('/');
        if (string.IsNullOrWhiteSpace(baseUrl))
            throw new InvalidOperationException("Wopi:CollaboraBaseUrl must be configured to resolve editor URLs.");

        var endpoint = $"{baseUrl}/hosting/discovery";
        logger.LogDebug("Fetching WOPI discovery from {Endpoint}", endpoint);

        await using var stream = await httpClient.GetStreamAsync(endpoint, cancellationToken);
        var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);

        var edit = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var view = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var action in document.Descendants("action"))
        {
            var name = action.Attribute("name")?.Value;
            var ext = action.Attribute("ext")?.Value;
            var urlSrc = action.Attribute("urlsrc")?.Value;

            var target = string.Equals(name, "edit", StringComparison.OrdinalIgnoreCase) ? edit
                : string.Equals(name, "view", StringComparison.OrdinalIgnoreCase) ? view
                : null;
            if (target is null)
                continue;

            if (string.IsNullOrWhiteSpace(ext) || string.IsNullOrWhiteSpace(urlSrc))
                continue;

            target.TryAdd(ext, UrlSrcPlaceholders().Replace(urlSrc, string.Empty));
        }

        logger.LogInformation("WOPI discovery loaded: {EditCount} editable, {ViewCount} viewable file types",
            edit.Count, view.Count);
        return new DiscoveryActions(edit, view);
    }
}
