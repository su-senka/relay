using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetPersonalAssignmentsCounts;

public record GetPersonalAssignmentsCountsQuery(Guid PersonGuid) : IRequest<GetPersonalAssignmentsCountsResponse>;
