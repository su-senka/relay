using Relay.Core.Features.Attachments.Models;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IAttachmentsRepository
{
    Task<Domain.Entities.Attachment> GetByIdAsync(int id);

    Task<IEnumerable<Domain.Entities.Attachment>> GetAttachmentsByAssignmentAsync(int id);

    Task<(IEnumerable<Domain.Entities.Attachment> Items, int Total)> GetPaginatedAssignments(AttachmentGridFilters filters);

    Task AddAsync(Domain.Entities.Attachment attachment);

    Task UpdateAsync(Domain.Entities.Attachment attachment);

    Task<bool> ExistsActiveByNameAsync(int assignmentId, string name, CancellationToken ct = default);

    Task<Domain.Entities.Attachment?> GetByAssignmentAndNameAsync(int assignmentId, string name, CancellationToken ct = default);

    Task<IReadOnlyList<(string FilePath, bool IsHidden)>> GetStorageIndexAsync(CancellationToken ct = default);
}
