using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Attachments.Models;

namespace Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

public class GetPagedAttachmentsHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentAuthorizationService authorization,
    ICurrentUserPrincipal currentUser)
    : IRequestHandler<GetPagedAttachmentsQuery, AdminAttachmentPageDto>
{
    public async Task<AdminAttachmentPageDto> Handle(GetPagedAttachmentsQuery request, CancellationToken cancellationToken)
    {
        var filter = ToAttachmentGridFilters(request.Filters);
        var (attachments, total) = await unitOfWork.AttachmentsRepository.GetPaginatedAssignments(filter);

        var rows = await MapRowsAsync(attachments.ToList(), filter.DepartmentId);
        return new AdminAttachmentPageDto { Total = total, Items = rows };
    }

    /// <summary>The rows with their authors and what the caller may do; at most one page, so the per-task checks stay small.</summary>
    internal async Task<IReadOnlyList<AdminAttachmentRowDto>> MapRowsAsync(IReadOnlyList<Attachment> attachments, int? requestedDepartmentId)
    {
        var user = currentUser.Principal;
        var isSuperAdmin = user?.IsSuperAdmin() == true;
        var adCache = await AssignmentBaseDataMap.FetchAdUsersAsync(directory, attachments.Select(a => a.AuthorGuid));

        var canWrite = new Dictionary<int, bool>();
        var rows = new List<AdminAttachmentRowDto>(attachments.Count);
        foreach (var a in attachments)
        {
            var mayDelete = false;
            if (!a.IsHidden && user is not null)
            {
                if (!canWrite.TryGetValue(a.AssignmentId, out mayDelete))
                    canWrite[a.AssignmentId] = mayDelete = await authorization.CanWriteAttachmentsAsync(a.AssignmentId, user);
            }

            rows.Add(new AdminAttachmentRowDto
            {
                Id = a.Id,
                AssignmentId = a.AssignmentId,
                AssignmentCode = a.Assignment.Code,
                AssignmentName = a.Assignment.Name,
                AssignmentIsLocked = a.Assignment.IsLocked,
                PrimaryDepartmentId = a.Assignment.PrimaryDepartmentId,
                PrimaryDepartmentCode = a.Assignment.PrimaryDepartment.Code,
                IsSharedIn = requestedDepartmentId is not null && a.Assignment.PrimaryDepartmentId != requestedDepartmentId,
                FileName = a.Name,
                ContentType = a.ContentType,
                SizeBytes = a.SizeBytes,
                Author = adCache[a.AuthorGuid],
                DateInserted = a.DateInserted,
                DateModified = a.DateModified,
                IsHidden = a.IsHidden,
                CanDelete = mayDelete,
                CanRestore = isSuperAdmin && a.IsHidden
            });
        }

        return rows;
    }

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
            AddedBy = bo.AddedBy,
            State = bo.State,
            Sort = bo.Sort
        };
}
