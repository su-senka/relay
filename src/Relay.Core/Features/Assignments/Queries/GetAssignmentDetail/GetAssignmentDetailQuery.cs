using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentDetail;

public record GetAssignmentDetailQuery(int Id) : IRequest<AssignmentDetail>;
