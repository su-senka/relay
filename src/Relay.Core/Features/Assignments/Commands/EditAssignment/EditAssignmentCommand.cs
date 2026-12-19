using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment;

namespace Relay.Core.Features.Assignments.Commands.EditAssignment;

public record EditAssignmentCommand(
    EditAssignmentRequest Request,
    string UserGuid
) : IRequest<EditAssignmentResponse>;
