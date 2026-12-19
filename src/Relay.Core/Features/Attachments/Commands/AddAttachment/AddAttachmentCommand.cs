using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Http;
using Relay.Core.Common.Behaviors;
using Relay.Core.Features.Attachments.Contracts.Commands.AddAttachment;

namespace Relay.Core.Features.Attachments.Commands.AddAttachment;

public record AddAttachmentCommand(
    IFormFile File,
    AddAttachmentRequest Metadata
) : IRequest<AddAttachmentResponse>, ISelfAuthorizedCommand;
