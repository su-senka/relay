namespace Relay.Core.Features.Auditing;

public interface IAssignmentHistoryService
{
    /// <param name="excludeKinds">Kinds left out before paging, so <paramref name="maxCorrelations"/>
    /// still counts only what is returned (e.g. attachment entries for someone who may not read
    /// the attachments).</param>
    Task<IReadOnlyList<AssignmentChangeLogEntry>> GetChangeLogAsync(
        int assignmentId, DateTime? sinceUtc = null, int? maxCorrelations = null,
        IReadOnlyCollection<AssignmentChangeKind>? excludeKinds = null,
        CancellationToken cancellationToken = default);

    Task<AssignmentSnapshot?> ReconstructAsOfAsync(
        int assignmentId, DateTime asOfUtc, CancellationToken cancellationToken = default);
}
