using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;

namespace Relay.Core.Features.Attachments.Commands.DeleteAttachment;

public record DeleteAttachmentCommand(int Id, string UserGuid) : IRequest, ISelfAuthorizedCommand;
