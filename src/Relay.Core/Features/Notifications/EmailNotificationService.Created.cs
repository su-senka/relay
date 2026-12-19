using Hangfire;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Helpers;
using Relay.Core.Features.Mentions;
using Relay.Core.Features.Notifications.Models;
using Relay.Core.Features.Persons.Models;

namespace Relay.Core.Features.Notifications;

/// <summary>"Top-level task created" / "Sub-task created".</summary>
public partial class EmailNotificationService
{
    public async Task NotifyAssignmentCreatedAsync(int assignmentId, CancellationToken cancellationToken = default)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);

            // Mentioned in the Description. Someone who is only in Informed was added
            // to it, by the form or by the mention: the Mention says so, and replaces the creation notice for
            // them while it is on.
            var mentioned = RichRefs.PersonGuids(assignment.Description).Where(g => g != assignment.CreatedByGuid).ToList();
            var onlyInformed = mentioned.Where(g => g != assignment.ResponsibleGuid
                && assignment.AssignmentPeople.Where(p => p.PersonGuid == g).All(p => p.Relationship == Relationship.Informed)
                && assignment.AssignmentPeople.Any(p => p.PersonGuid == g)).ToList();
            var toldByMention = await MentionNoticeRecipientsAsync(onlyInformed);

            // Everyone on it, its Responsible and, near the top, its departments' admins; not whoever created it
            //.
            var recipients = Recipients.Of(assignment).Participants().Owner()
                .Except(assignment.CreatedByGuid)
                .Except(toldByMention);
            // Depth from the tree (1 = top level), not the stored Level: older rows may count differently.
            if (assignment.HierarchyPath.GetLevel() <= _options.AdminInformedUpToLevel)
                recipients.Add(assignment.AssignmentDepartments.SelectMany(x => x.Department.Admins).Select(a => a.GUID));

            var solvers = await MapPeopleBo(assignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Solver).ToList());
            var coworkers = await MapPeopleBo(assignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Coworker).ToList());
            var informed = await MapPeopleBo(assignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Informed).ToList());
            var emailData = await BuildAssignmentCreatedEmailDataAsync(assignment, solvers, coworkers, informed);

            var subject = Subject(assignment, assignment.ParentId == null ? "Top-level task created" : "Sub-task created");

            if (mentioned.Count > 0)
                await NotifyMentionedAsync(assignment.Id, mentioned, onlyInformed, assignment.CreatedByGuid, MentionSource.Description, cancellationToken);

            await SendAsync(recipients.ToList(), NotificationType.AssignmentCreated, subject, assignment.Id,
                "AssignmentCreated", emailData, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send AssignmentCreated notification for assignment {AssignmentId}", assignmentId);
            throw;
        }
    }

    private async Task<AssignmentCreatedEmailData> BuildAssignmentCreatedEmailDataAsync(
        Assignment assignment,
        List<PersonDto> solvers,
        List<PersonDto> coworkers,
        List<PersonDto> informed)
    {
        var author = await MapPersonBo(assignment.CreatedByGuid);

        // As Detail names them: level 1 has a position holder and no
        // Responsible; below it the Responsible is a person.
        var functionLabel = assignment.ParentId == null && assignment.Position is { } function
            ? PositionGuard.Label(function)
            : null;
        var ownerName = assignment.ParentId != null ? (await MapPersonBo(assignment.ResponsibleGuid)).DisplayName : null;

        var departmentCodes = assignment.AssignmentDepartments.Select(x => x.Department.Code).ToList();

        return new AssignmentCreatedEmailData
        {
            ParentId = assignment.ParentId,
            Year = assignment.Year,
            AuthorName = author.DisplayName,
            AssignmentUri = BuildDetailUri(assignment.Id),
            AssignmentCode = assignment.Code.SeparateCodeForView(),
            AssignmentName = assignment.Name,
            Description = assignment.Description,
            PositionLabel = functionLabel,
            OwnerName = ownerName,
            SolverNames = solvers.Select(s => s.DisplayName).ToList(),
            CoworkerNames = coworkers.Select(c => c.DisplayName).ToList(),
            InformedNames = informed.Select(i => i.DisplayName).ToList(),
            DepartmentCodes = departmentCodes,
            DepartmentText = departmentCodes.Count == 1 ? $"department {departmentCodes[0]}" : $"departments {string.Join(", ", departmentCodes)}",
        };
    }
}
