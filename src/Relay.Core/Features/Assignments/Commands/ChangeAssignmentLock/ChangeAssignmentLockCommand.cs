using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentLock;

namespace Relay.Core.Features.Assignments.Commands.ChangeAssignmentLock;

public record ChangeAssignmentLockCommand(
    ChangeAssignmentLockRequest Request,
    string UserGuid) : IRequest<ChangeAssignmentLockResponse>;
