using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;

namespace Relay.Core.Features.Profile.Commands.DeleteProfilePhoto;

public record DeleteProfilePhotoCommand(Guid PersonGuid) : IRequest<Nothing>, ISelfAuthorizedCommand;
