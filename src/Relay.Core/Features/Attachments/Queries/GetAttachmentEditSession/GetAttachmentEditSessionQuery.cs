using Relay.Core.Common.Messaging;
using Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentEditSession;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentEditSession;

public record GetAttachmentEditSessionQuery(int AttachmentId, Guid UserGuid, string UserName, bool CanWrite)
    : IRequest<GetAttachmentEditSessionResponse>;
