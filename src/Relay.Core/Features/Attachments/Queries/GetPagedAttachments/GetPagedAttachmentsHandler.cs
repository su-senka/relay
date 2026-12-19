using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

public class GetPagedAttachmentsHandler(IUnitOfWork unitOfWork, IPeopleDirectory directory)
    : IRequestHandler<GetPagedAttachmentsQuery, AttachmentGridDataDto>
{
    public async Task<AttachmentGridDataDto> Handle(GetPagedAttachmentsQuery request, CancellationToken cancellationToken)
    {
        var filter = ToAttachmentGridFilters(request.Filters);
        var (attachments, total) = await unitOfWork.AttachmentsRepository.GetPaginatedAssignments(filter);

        var adCache = await AssignmentBaseDataMap.FetchAdUsersAsync(
            directory,
            attachments.Select(a => a.AuthorGuid)
                .Concat(attachments.SelectMany(a => AssignmentBaseDataMap.CollectAdGuids(a.Assignment))));

        var attachmentsBo = attachments.Select(a => MapAttachmentBo(a, adCache)).ToArray();

        return new AttachmentGridDataDto { Total = total, Items = attachmentsBo };
    }

    private static AttachmentBo MapAttachmentBo(Attachment attachment, IReadOnlyDictionary<Guid, PersonDto> adCache)
        => new()
        {
            Id = attachment.Id,
            AssignmentId = attachment.AssignmentId,
            Author = adCache[attachment.AuthorGuid],
            Note = attachment.Note,
            DateInserted = attachment.DateInserted,
            SafeFileName = attachment.Name,
            IsHidden = attachment.IsHidden,
            ContentType = attachment.ContentType,
            Assignment = AssignmentBaseDataMap.Map(attachment.Assignment, adCache)
        };

    public static AttachmentGridFilters ToAttachmentGridFilters(AttachmentGridFiltersBo bo)
        => new()
        {
            DepartmentId = bo.DepartmentId,
            Year = bo.Year,
            Skip = bo.Skip,
            Take = bo.Take,
            Section = bo.Section == null ? null : new Section { Id = bo.Section.Id, Name = bo.Section.Name },
            Name = bo.Name,
            AssignmentCode = bo.AssignmentCode,
            AssignmentName = bo.AssignmentName,
            DateAssignmentAddedFrom = bo.DateAssignmentAddedFrom,
            DateAssignmentAddedTo = bo.DateAssignmentAddedTo,
            DateAddedFrom = bo.DateAddedFrom,
            DateAddedTo = bo.DateAddedTo,
            AddedBy = bo.AddedBy
        };
}
