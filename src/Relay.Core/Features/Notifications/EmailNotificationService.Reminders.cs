using Relay.Core.Common.Calendar;
using Microsoft.Extensions.Logging;
using Relay.Core.Common.Extensions;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Notifications.Models;

namespace Relay.Core.Features.Notifications;

/// <summary>
/// Deadline reminders, the daily job at the configured time (Calendar options): 1 and 3 working days before
/// the deadline, and once on the first working day after it, for ongoing tasks, to the solvers, coworkers and
/// responsible person, whatever their per-task switches.
/// </summary>
public partial class EmailNotificationService
{
    private IWorkingCalendar Calendar => calendar ?? WorkingCalendar.Default;

    /// <summary>Today's date in the calendar's time zone, never the server's <see cref="DateTime.Today"/>.</summary>
    private DateOnly CalendarToday() => Calendar.Today(time ?? TimeProvider.System);

    public async Task NotifyAssignmentsDueAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var daysBefore = config.GetDaysBeforeDueNotificationSettings();
            if (daysBefore == null)
            {
                logger.LogError("Failed retrieving DaysBeforeDue from configuration");
                return;
            }

            var today = CalendarToday();
            var windows = DueWindows.For(today, daysBefore.Where(n => n >= 1), Calendar);
            if (windows.Count == 0)
            {
                logger.LogInformation("NotifyAssignmentsDue: {Today} is not a working day, nothing to send", today);
                return;
            }

            var failed = 0;
            foreach (var window in windows)
            foreach (var assignment in await unitOfWork.AssignmentRepository.GetAssignmentsDueBetweenAsync(
                         window.Deadlines.FromExclusive, window.Deadlines.ToInclusive))
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (window.WorkingDays is { } n)
                        await NotifySingleAssignmentDueAsync(assignment, n, today, cancellationToken);
                    else
                        await NotifySingleAssignmentOverdueAsync(assignment, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
                catch (Exception ex)
                {
                    // DATA-02: one bad task must not stop the rest, and the job must not throw, or Hangfire
                    // would retry it and resend the mails of the tasks before it.
                    failed++;
                    logger.LogError(ex, "Due date notification failed for assignment {AssignmentId}", assignment.Id);
                }
            }

            if (failed > 0)
                logger.LogError("NotifyAssignmentsDue job finished with {FailedCount} failed assignment(s)", failed);
            else
                logger.LogInformation("Completed NotifyAssignmentsDue job for {Today}", today);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send due date notifications");
            throw;
        }
    }

    /// <summary>Solver, Coworker and Responsible; not Informed.</summary>
    private static List<Guid> ReminderRecipients(Assignment assignment)
        => Recipients.Of(assignment).Roles(Relationship.Solver, Relationship.Coworker).Owner().ToList();

    private async Task NotifySingleAssignmentDueAsync(Assignment assignment, int workingDays, DateOnly today, CancellationToken cancellationToken)
    {
        var deadline = DateOnly.FromDateTime(assignment.DateOfExpectedCompletion);
        var emailData = new AssignmentDueEmailData
        {
            AssignmentUri = BuildDetailUri(assignment.Id),
            WorkingDays = workingDays,
            CalendarDays = deadline.DayNumber - today.DayNumber,
            Remaining = RemainingWorkingDays(workingDays),
            Name = assignment.Name,
            Code = assignment.Code.SeparateCodeForView(),
            DateOfExpectedCompletion = assignment.DateOfExpectedCompletion.ToCustomFormat(),
        };

        // The subject like every other notice.
        await SendAsync(ReminderRecipients(assignment), NotificationType.AssignmentDue,
            Subject(assignment, "Deadline approaching"), assignment.Id, "AssignmentDueDate", emailData, cancellationToken);
    }

    private async Task NotifySingleAssignmentOverdueAsync(Assignment assignment, CancellationToken cancellationToken)
    {
        var emailData = new AssignmentOverdueEmailData
        {
            AssignmentUri = BuildDetailUri(assignment.Id),
            Name = assignment.Name,
            Code = assignment.Code.SeparateCodeForView(),
            DateOfExpectedCompletion = assignment.DateOfExpectedCompletion.ToCustomFormat(),
        };

        await SendAsync(ReminderRecipients(assignment), NotificationType.AssignmentOverdue,
            Subject(assignment, "Deadline passed"), assignment.Id, "AssignmentOverdue", emailData, cancellationToken);
    }

    /// <summary>"1 working day left", "3 working days left".</summary>
    public static string RemainingWorkingDays(int n) => n == 1 ? "1 working day left" : $"{n} working days left";
}
