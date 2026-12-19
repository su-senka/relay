using Relay.Core.Common.Messaging;
using Relay.Core.Features.Attachments.Contracts.Queries.GetAttachmentEditSession;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentEditSession;

/// <param name="ReadOnly">The eye: a session that never writes, for any type the web can show.</param>
public record GetAttachmentEditSessionQuery(
    int AttachmentId, Guid UserGuid, string UserName, bool CanWrite, bool IsSuperAdmin = false, bool ReadOnly = false)
    : IRequest<GetAttachmentEditSessionResponse>;
