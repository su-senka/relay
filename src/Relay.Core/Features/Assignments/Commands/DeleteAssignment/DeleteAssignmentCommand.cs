using Relay.Core.Common.Messaging;

namespace Relay.Core.Features.Assignments.Commands.DeleteAssignment;

public record DeleteAssignmentCommand(int Id) : IRequest;
