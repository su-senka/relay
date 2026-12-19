using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Logging;
using Relay.Core.Features.Attachments.Queries.AuditAttachmentStorage;

namespace Relay.Core.Features.Attachments;

public class AttachmentStorageAuditJob(IMediator mediator, ILogger<AttachmentStorageAuditJob> logger)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        var result = await mediator.Send(new AuditAttachmentStorageQuery(), cancellationToken);

        if (!result.Supported)
        {
            logger.LogDebug("Attachment storage audit skipped: provider does not support inventory.");
            return;
        }

        if (result.MissingFileCount > 0)
        {
            logger.LogError(
                "Attachment storage audit: {MissingCount} active attachment(s) have NO file in storage (data loss — restore from backup). First: {Examples}",
                result.MissingFileCount,
                string.Join("; ", result.MissingFiles.Take(10)));
        }

        if (result.OrphanFileCount > 0)
        {
            logger.LogWarning(
                "Attachment storage audit: {OrphanCount} file(s) in storage without a database row (leaked space). First: {Examples}",
                result.OrphanFileCount,
                string.Join("; ", result.OrphanFiles.Take(10)));
        }

        if (!result.HasDrift)
        {
            logger.LogInformation(
                "Attachment storage audit: consistent ({RowCount} rows, {FileCount} files).",
                result.DatabaseRowCount,
                result.StorageFileCount);
        }
    }
}
