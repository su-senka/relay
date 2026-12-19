using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Logging;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments.Queries.AuditAttachmentStorage;

namespace Relay.Core.Features.Attachments;

public class AttachmentStorageAuditJob(
    IMediator mediator,
    IUnitOfWork unitOfWork,
    IFileStorageService fileStorage,
    ILogger<AttachmentStorageAuditJob> logger)
{
    private const int BackfillBatchSize = 500;

    public async Task RunAsync(CancellationToken cancellationToken)
    {
        await AuditAsync(cancellationToken);
        await BackfillSizesAsync(cancellationToken);
    }

    // Rows from before issue #1 have no size. Filled here, not in the audit query: that query is also
    // the read-only storage-audit endpoint.
    public async Task BackfillSizesAsync(CancellationToken cancellationToken)
    {
        int filled = 0, missing = 0, afterId = 0;
        while (true)
        {
            var rows = await unitOfWork.AttachmentsRepository
                .GetRowsWithoutSizeAsync(afterId, BackfillBatchSize, cancellationToken);
            if (rows.Count == 0)
                break;

            var sizes = new Dictionary<int, long>();
            foreach (var (id, filePath) in rows)
            {
                try
                {
                    sizes[id] = (await fileStorage.GetInfoAsync(filePath, cancellationToken)).Length;
                }
                catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or KeyNotFoundException)
                {
                    missing++; // the audit above already reports missing files
                    logger.LogDebug("Attachment {AttachmentId}: no file at {FilePath}, size not set.", id, filePath);
                }
            }

            await unitOfWork.AttachmentsRepository.SetSizesAsync(sizes, cancellationToken);
            filled += sizes.Count;
            afterId = rows[^1].Id;
        }

        if (filled + missing > 0)
            logger.LogInformation("Attachment sizes backfilled: {Filled} rows ({Missing} files missing).", filled, missing);
    }

    private async Task AuditAsync(CancellationToken cancellationToken)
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
