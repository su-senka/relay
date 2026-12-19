using Relay.Core.Features.Attachments.Models;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IAttachmentsRepository
{
    Task<Domain.Entities.Attachment> GetByIdAsync(int id);

    Task<IEnumerable<Domain.Entities.Attachment>> GetAttachmentsByAssignmentAsync(int id);

    Task<(IEnumerable<Domain.Entities.Attachment> Items, int Total)> GetPaginatedAssignments(AttachmentGridFilters filters);

    Task<IReadOnlyList<Domain.Entities.Attachment>> GetForExportAsync(AttachmentGridFilters filters, int take, CancellationToken ct = default);

    Task AddAsync(Domain.Entities.Attachment attachment);

    Task UpdateAsync(Domain.Entities.Attachment attachment);

    Task<bool> ExistsActiveByNameAsync(int assignmentId, string name, CancellationToken ct = default);

    Task<Domain.Entities.Attachment?> GetByAssignmentAndNameAsync(int assignmentId, string name, CancellationToken ct = default);

    Task<IReadOnlyList<(string FilePath, bool IsHidden)>> GetStorageIndexAsync(CancellationToken ct = default);

    /// <summary>
    /// Rows whose size was never measured, hidden ones included: their file is still on disk.
    /// Keyset by <paramref name="afterId"/> so a row whose file is missing, and stays null, cannot hold the loop.
    /// </summary>
    Task<IReadOnlyList<(int Id, string FilePath)>> GetRowsWithoutSizeAsync(int afterId, int take, CancellationToken ct = default);

    Task SetSizesAsync(IReadOnlyDictionary<int, long> sizes, CancellationToken ct = default);
}
