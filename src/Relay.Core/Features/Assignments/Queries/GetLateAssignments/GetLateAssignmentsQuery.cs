using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Assignments.Contracts.Queries.LateAssignments;

namespace Relay.Core.Features.Assignments.Queries.GetLateAssignments;

public record GetLateAssignmentsQuery(LateAssignmentsRequest Filters) : IRequest<SectionStatistics>;
