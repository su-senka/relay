using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;

namespace Relay.Core.Features.Assignments.Commands.ReviewAssignment;

public record ReviewAssignmentCommand(
    ReviewAssignmentRequest Request,
    string UserGuid
) : IRequest<ReviewAssignmentResponse>;
