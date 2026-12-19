using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;
using Relay.Core.Features.Profile.Contracts.Commands.SetProfilePhoto;

namespace Relay.Core.Features.Profile.Commands.SetProfilePhoto;

public record SetProfilePhotoCommand(Guid PersonGuid, byte[] RawImage)
    : IRequest<SetProfilePhotoResponse>, ISelfAuthorizedCommand;
