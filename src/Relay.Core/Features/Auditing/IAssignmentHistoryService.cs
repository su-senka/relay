namespace Relay.Core.Features.Auditing;

public interface IAssignmentHistoryService
{
    Task<IReadOnlyList<AssignmentChangeLogEntry>> GetChangeLogAsync(
        int assignmentId, DateTime? sinceUtc = null, int? maxCorrelations = null,
        CancellationToken cancellationToken = default);

    Task<AssignmentSnapshot?> ReconstructAsOfAsync(
        int assignmentId, DateTime asOfUtc, CancellationToken cancellationToken = default);
}
