using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Relay.Infra.FileStorage.Configuration;

namespace Relay.Api.HealthChecks;

public class AttachmentStorageHealthCheck(IOptions<FileStorageOptions> options) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(
        HealthCheckContext healthCheckContext, CancellationToken cancellationToken = default)
    {
        var config = options.Value;
        var root = Path.GetFullPath(config.Root);

        try
        {
            Directory.CreateDirectory(root);

            var probePath = Path.Combine(root, $".healthz-{Guid.NewGuid():N}.tmp");
            await File.WriteAllTextAsync(probePath, "probe", cancellationToken);
            File.Delete(probePath);
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy($"Attachment storage root '{root}' is not writable.", ex);
        }

        var freeBytes = new DriveInfo(root).AvailableFreeSpace;
        var freeGb = freeBytes / 1024d / 1024d / 1024d;
        var data = new Dictionary<string, object>
        {
            ["root"] = root,
            ["freeSpaceGb"] = Math.Round(freeGb, 1),
            ["thresholdGb"] = config.MinimumFreeSpaceGb
        };

        return freeGb < config.MinimumFreeSpaceGb
            ? HealthCheckResult.Degraded($"Free space {freeGb:F1} GB below threshold {config.MinimumFreeSpaceGb} GB.", data: data)
            : HealthCheckResult.Healthy($"Writable, {freeGb:F1} GB free.", data);
    }
}
