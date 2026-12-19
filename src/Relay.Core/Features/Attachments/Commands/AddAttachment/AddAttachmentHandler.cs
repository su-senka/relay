using Relay.Core.Common.Messaging;
using Microsoft.AspNetCore.Http;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Attachments.Exceptions;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Attachments;
using Relay.Core.Features.Attachments.Contracts.Commands.AddAttachment;

namespace Relay.Core.Features.Attachments.Commands.AddAttachment;

public class AddAttachmentHandler(
    IUnitOfWork unitOfWork,
    IFileStorageService fileStorage,
    IAuditContext auditContext)
    : IRequestHandler<AddAttachmentCommand, AddAttachmentResponse>
{
    public async Task<AddAttachmentResponse> Handle(AddAttachmentCommand request, CancellationToken cancellationToken)
    {
        var id = await AddNewAttachmentAsync(request.File, request.Metadata, cancellationToken);

        return new AddAttachmentResponse { Id = id };
    }

    public async Task<int> AddNewAttachmentAsync(IFormFile file, AddAttachmentRequest request, CancellationToken token = default)
    {
        if (request.AssignmentId <= 0)
            throw new ArgumentOutOfRangeException(nameof(request.AssignmentId));

        if (!Guid.TryParse(request.AuthorGuid, out var authorGuid))
            throw new ArgumentException("Invalid author GUID.", nameof(request.AuthorGuid));

        var storageKey = await unitOfWork.AssignmentRepository
            .GetAssignmentStorageKeyAsync(request.AssignmentId, token);

        var folder = AssignmentFolderHelper.ToStorageFolder(storageKey);
        var safeFileName = FileNameSanitizer.Sanitize(file.FileName);

        var existing = await unitOfWork.AttachmentsRepository
            .GetByAssignmentAndNameAsync(request.AssignmentId, safeFileName, token);

        if (existing is { IsHidden: false } && !request.Overwrite)
            throw new DuplicateAttachmentException(
                $"An active attachment named '{safeFileName}' already exists for assignment {request.AssignmentId}.");

        var now = DateTime.UtcNow; // the client's DateInserted is ignored (DATA-04)

        await using var stream = file.OpenReadStream();
        var storageIdentifier = await fileStorage.SaveFileAsync(
            folder: folder,
            fileName: safeFileName,
            content: stream,
            assignmentId: request.AssignmentId, cancellationToken: token);

        auditContext.Actor = authorGuid;
        auditContext.Raise(new AttachmentAdded(request.AssignmentId, safeFileName));

        if (existing == null)
        {
            var entity = new Domain.Entities.Attachment
            {
                AssignmentId = request.AssignmentId,
                Name = safeFileName,
                AuthorGuid = authorGuid,
                DateInserted = now,
                FilePath = storageIdentifier,
                ContentType = file.ContentType,
                SizeBytes = file.Length
            };
            await unitOfWork.AttachmentsRepository.AddAsync(entity);
            return entity.Id;
        }

        existing.AuthorGuid = authorGuid;
        existing.DateInserted = now;
        existing.ContentType = file.ContentType;
        existing.FilePath = storageIdentifier;
        existing.SizeBytes = file.Length;
        existing.IsHidden = false;

        await unitOfWork.AttachmentsRepository.UpdateAsync(existing);
        return existing.Id;
    }
}
