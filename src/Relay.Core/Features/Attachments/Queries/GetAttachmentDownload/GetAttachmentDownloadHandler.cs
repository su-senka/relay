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

        var fileBytes = await fileStorage.GetFileAsync(attachment.FilePath, cancellationToken);

        return new AttachmentDownload
        {
            ContentType = attachment.ContentType,
            FileBytes = fileBytes,
            DownloadName = attachment.Name
        };
    }
}
