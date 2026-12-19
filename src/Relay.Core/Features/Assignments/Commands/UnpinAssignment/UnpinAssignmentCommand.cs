using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;

namespace Relay.Core.Features.Assignments.Commands.UnpinAssignment;

public record UnpinAssignmentCommand(int AssignmentId, string UserId) : IRequest, ISelfAuthorizedCommand;
