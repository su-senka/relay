using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Auditing;

namespace Relay.Core.Features.Attachments.Commands.DeleteAttachment;

public class DeleteAttachmentHandler(
    IUnitOfWork unitOfWork,
    ICurrentUserAccessor currentUser,
    IAuditContext auditContext) : IRequestHandler<DeleteAttachmentCommand>
{
    public async Task Handle(DeleteAttachmentCommand request, CancellationToken cancellationToken)
    {
        await HideAttachment(request.Id);
    }

    public async Task HideAttachment(int id)
    {
        var attachment = await unitOfWork.AttachmentsRepository.GetByIdAsync(id);
        attachment.IsHidden = true;

        auditContext.Actor = currentUser.GetActor();
        auditContext.Raise(new AttachmentRemoved(attachment.AssignmentId, attachment.Name));

        await unitOfWork.AttachmentsRepository.UpdateAsync(attachment);
    }
}
