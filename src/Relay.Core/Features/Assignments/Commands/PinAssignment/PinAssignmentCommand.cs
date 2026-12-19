using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Assignments.Commands.PinAssignment;

public record PinAssignmentCommand(int AssignmentId, string UserId) : IRequest<PinResult>, ISelfAuthorizedCommand;
