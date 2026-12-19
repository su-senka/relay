using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Wopi;

namespace Relay.Api.HealthChecks;

public class CollaboraHealthCheck(
    IWopiEditorUrlResolver editorUrlResolver,
    IOptions<WopiOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext healthCheckContext, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(options.Value.CollaboraBaseUrl))
            return HealthCheckResult.Healthy("Not configured (online editing disabled).");

        try
        {
            var editUrl = await editorUrlResolver.GetEditUrlAsync(".docx", cancellationToken);

            return string.IsNullOrEmpty(editUrl)
                ? HealthCheckResult.Degraded("Collabora discovery reachable but offers no docx edit action.")
                : HealthCheckResult.Healthy("Collabora edit action available.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Degraded("Collabora discovery unreachable.", ex);
        }
    }
}
