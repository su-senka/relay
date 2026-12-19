using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.FileStorage;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments.Exceptions;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Attachments.Commands.RestoreAttachment;

public class RestoreAttachmentHandler(
    IUnitOfWork unitOfWork,
    IFileStorageService fileStorage,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext) : IRequestHandler<RestoreAttachmentCommand>
{
    public async Task Handle(RestoreAttachmentCommand request, CancellationToken cancellationToken)
    {
        var attachments = unitOfWork.AttachmentsRepository;
        var attachment = await attachments.GetByIdAsync(request.Id); // KeyNotFoundException -> 404

        if (!attachment.IsHidden)
            throw new AttachmentRestoreConflictException("The attachment isn't deleted.");

        // GetDepartmentIdAsync honours the soft-delete filter: null = the task is gone.
        if (await unitOfWork.AssignmentRepository.GetDepartmentIdAsync(attachment.AssignmentId) is null)
            throw new AttachmentRestoreConflictException("The attachment's task is deleted.");

        // The filtered unique index (AssignmentId, Name) would refuse it anyway; say why.
        if (await attachments.ExistsActiveByNameAsync(attachment.AssignmentId, attachment.Name, cancellationToken))
            throw new AttachmentRestoreConflictException("The task already has an active attachment with the same name.");

        long length;
        try
        {
            length = (await fileStorage.GetInfoAsync(attachment.FilePath, cancellationToken)).Length;
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException or KeyNotFoundException)
        {
            throw new AttachmentRestoreConflictException("The attachment's file is missing from storage.");
        }

        attachment.IsHidden = false;
        attachment.DateDeleted = null;
        attachment.SizeBytes ??= length;

        auditContext.Actor = currentUser.GetActor();
        auditContext.Raise(new AttachmentRestored(attachment.AssignmentId, attachment.Name));

        await attachments.UpdateAsync(attachment);
    }
}
