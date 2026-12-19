using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments.Models;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentDownload;

public class GetAttachmentDownloadHandler(IUnitOfWork unitOfWork, IFileStorageService fileStorage)
    : IRequestHandler<GetAttachmentDownloadQuery, AttachmentDownload>
{
    public async Task<AttachmentDownload> Handle(GetAttachmentDownloadQuery request, CancellationToken cancellationToken)
    {
        var attachment = await unitOfWork.AttachmentsRepository.GetByIdAsync(request.Id);

        // A deleted file stays on disk but is gone for everyone (SEC-05); restore is disabled.
        if (attachment.IsHidden || attachment.DateDeleted is not null)
            throw new KeyNotFoundException($"Attachment {request.Id} was not found.");

        var content = await fileStorage.OpenReadAsync(attachment.FilePath, cancellationToken);

        return new AttachmentDownload
        {
            ContentType = attachment.ContentType,
            Content = content,
            DownloadName = attachment.Name
        };
    }
}
