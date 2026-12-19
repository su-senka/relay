using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;

namespace Relay.Core.Features.Assignments.Commands.CreateAssignment;

public record CreateAssignmentCommand(
    CreateAssignmentRequest Request,
    string UserGuid,
    bool IsAdmin,
    int AllowBackdatedTaskDays)
    : IRequest<CreateAssignmentResponse>;
