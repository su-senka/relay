using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments.Contracts.Queries.AuditAttachmentStorage;

namespace Relay.Core.Features.Attachments.Queries.AuditAttachmentStorage;

public class AuditAttachmentStorageHandler(
    IUnitOfWork unitOfWork,
    IEnumerable<IFileStorageInventory> inventories)
    : IRequestHandler<AuditAttachmentStorageQuery, AttachmentStorageAuditResponse>
{
    public async Task<AttachmentStorageAuditResponse> Handle(AuditAttachmentStorageQuery request, CancellationToken cancellationToken)
    {
        var inventory = inventories.FirstOrDefault();
        if (inventory is null)
        {
            return new AttachmentStorageAuditResponse
            {
                Supported = false,
                DatabaseRowCount = 0,
                StorageFileCount = 0,
                MissingFileCount = 0,
                OrphanFileCount = 0,
                MissingFiles = [],
                OrphanFiles = []
            };
        }

        var rows = await unitOfWork.AttachmentsRepository.GetStorageIndexAsync(cancellationToken);
        var storageFiles = await inventory.ListAllFilesAsync(cancellationToken);

        var storageSet = new HashSet<string>(storageFiles.Select(Normalize), StringComparer.OrdinalIgnoreCase);
        var referencedSet = new HashSet<string>(rows.Select(r => Normalize(r.FilePath)), StringComparer.OrdinalIgnoreCase);

        var missing = rows
            .Where(r => !r.IsHidden && !storageSet.Contains(Normalize(r.FilePath)))
            .Select(r => r.FilePath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var orphans = storageFiles
            .Where(f => !referencedSet.Contains(Normalize(f)))
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new AttachmentStorageAuditResponse
        {
            Supported = true,
            DatabaseRowCount = rows.Count,
            StorageFileCount = storageFiles.Count,
            MissingFileCount = missing.Count,
            OrphanFileCount = orphans.Count,
            MissingFiles = missing.Take(AttachmentStorageAuditResponse.MaxListedPaths).ToList(),
            OrphanFiles = orphans.Take(AttachmentStorageAuditResponse.MaxListedPaths).ToList()
        };
    }

    private static string Normalize(string identifier)
        => identifier.Replace('\\', '/').TrimStart('/');
}
