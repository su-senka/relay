using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Attachments.Contracts;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentsByAssignment;

public class GetAttachmentsByAssignmentHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory, IPersonsMapper personsMapper)
    : IRequestHandler<GetAttachmentsByAssignmentQuery, IReadOnlyList<AttachmentResponse>>
{
    public async Task<IReadOnlyList<AttachmentResponse>> Handle(
        GetAttachmentsByAssignmentQuery request,
        CancellationToken cancellationToken)
    {
        var attachments = await unitOfWork.AttachmentsRepository.GetAttachmentsByAssignmentAsync(request.AssignmentId);

        var attachmentBos = await Task.WhenAll(attachments.Select(MapAttachmentBoAsync));

        return attachmentBos.Select(bo => new AttachmentResponse
        {
            Id = bo.Id,
            SafeFileName = bo.SafeFileName,
            IsHidden = bo.IsHidden,
            ContentType = bo.ContentType,
            DateInserted = bo.DateInserted,
            DateModified = bo.DateModified,
            AssignmentId = bo.AssignmentId,
            Note = bo.Note,
            AuthorGuid = bo.Author.Guid,
            AuthorCommonName = bo.Author.DisplayName,
            AssignmentCode = bo.Assignment.Code
        }).ToList();
    }

    private async Task<AttachmentBo> MapAttachmentBoAsync(Domain.Entities.Attachment attachment)
    {
        var directoryPerson = await directory.GetPersonAsync(attachment.AuthorGuid);

        return new AttachmentBo
        {
            Id = attachment.Id,
            AssignmentId = attachment.AssignmentId,
            Author = personsMapper.ToPersonDto(directoryPerson),
            Note = attachment.Note,
            DateInserted = attachment.DateInserted,
            DateModified = attachment.DateModified,
            SafeFileName = attachment.Name,
            IsHidden = attachment.IsHidden,
            ContentType = attachment.ContentType
        };
    }
}
