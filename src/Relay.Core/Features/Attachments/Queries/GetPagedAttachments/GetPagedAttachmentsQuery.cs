using Relay.Core.Common.Messaging;
using Relay.Core.Features.Attachments.Models;

namespace Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

public record GetPagedAttachmentsQuery(AttachmentGridFiltersBo Filters) : IRequest<AdminAttachmentPageDto>;
