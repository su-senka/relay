using Relay.Core.Common.Messaging;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;

namespace Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;

public record ChangeAssignmentSharingCommand(
    ChangeAssignmentSharingRequest Request,
    string UserGuid) : IRequest<ChangeAssignmentSharingResponse>;
