using Relay.Core.Common.Messaging;
using Relay.Core.Features.Attachments.Models;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentDownload;

public record GetAttachmentDownloadQuery(int Id) : IRequest<AttachmentDownload>;
