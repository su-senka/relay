using Relay.Core.Common.Messaging;
using Relay.Core.Features.Attachments.Contracts.Queries.AuditAttachmentStorage;

namespace Relay.Core.Features.Attachments.Queries.AuditAttachmentStorage;

public record AuditAttachmentStorageQuery : IRequest<AttachmentStorageAuditResponse>;
