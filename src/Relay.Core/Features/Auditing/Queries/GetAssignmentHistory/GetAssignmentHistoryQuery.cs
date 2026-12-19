using Relay.Core.Common.Messaging;
using Relay.Core.Features.Auditing.Contracts.Queries.GetAssignmentHistory;

namespace Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;

public record GetAssignmentHistoryQuery(int AssignmentId, int MaxDaysOld, int Take)
    : IRequest<GetAssignmentHistoryResponse>;
