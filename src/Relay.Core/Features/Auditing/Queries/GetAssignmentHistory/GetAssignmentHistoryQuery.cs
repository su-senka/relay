using Relay.Core.Common.Messaging;
using Relay.Core.Features.Auditing.Contracts.Queries.GetAssignmentHistory;

namespace Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;

/// <param name="IncludeAttachments">False for someone who may read the assignment but not its
/// attachments: attachment entries (and with them the file names) are left out.</param>
/// <param name="All">The whole history, for the report: <paramref name="MaxDaysOld"/> and
/// <paramref name="Take"/> are ignored.</param>
public record GetAssignmentHistoryQuery(
    int AssignmentId, int MaxDaysOld, int Take, bool IncludeAttachments = true, bool All = false)
    : IRequest<GetAssignmentHistoryResponse>;
