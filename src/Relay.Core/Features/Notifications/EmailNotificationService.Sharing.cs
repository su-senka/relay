using Hangfire;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Security;
using Relay.Core.Extensions;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Notifications.Models;

namespace Relay.Core.Features.Notifications;

/// <summary>"Shared with …" and "No longer shared with …", to that department's admins.</summary>
public partial class EmailNotificationService
{
    public Task NotifyAssignmentSharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default)
        => NotifyDepartmentSharingChangeAsync(assignmentId, departmentId, isShare: true, cancellationToken);

    public Task NotifyAssignmentUnsharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default)
        => NotifyDepartmentSharingChangeAsync(assignmentId, departmentId, isShare: false, cancellationToken);

    private async Task NotifyDepartmentSharingChangeAsync(int assignmentId, int departmentId, bool isShare, CancellationToken cancellationToken)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);
            var department = await unitOfWork.DepartmentRepository.GetByIdAsync(departmentId);

            var admins = Recipients.Of(assignment).Add(department.Admins.Select(a => a.GUID)).ToList();

            var (notificationType, templateName, what) = isShare
                ? (NotificationType.AssignmentShared, "AssignmentShared", $"Shared with {department.DepartmentName}")
                : (NotificationType.AssignmentUnshared, "AssignmentUnshared", $"No longer shared with {department.DepartmentName}");

            var emailData = new AssignmentSharingEmailData
            {
                Year = assignment.Year,
                AssignmentUri = BuildDetailUri(assignment.Id),
                AssignmentCode = assignment.Code.SeparateCodeForView(),
                AssignmentName = assignment.Name,
                DepartmentName = department.DepartmentName,
            };

            await SendAsync(admins, notificationType, Subject(assignment, what), assignment.Id, templateName, emailData, cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to send Assignment{Action} notification for assignment {AssignmentId}, department {DepartmentId}",
                isShare ? "Shared" : "Unshared", assignmentId, departmentId);
            throw;
        }
    }
}
