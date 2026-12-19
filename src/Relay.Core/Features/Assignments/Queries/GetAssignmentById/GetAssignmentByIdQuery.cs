using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentById;

public record GetAssignmentByIdQuery(int Id) : IRequest<AssignmentResponse>;
