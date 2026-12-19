using Relay.Core.Extensions;

namespace Relay.Core.Features.Assignments.Validation;

/// <summary>
/// The assignment form's rules, enforced again on the server so no API caller can
/// save what the web form refuses. Messages are the form's own wording (formModel.ts).
/// </summary>
public static class AssignmentRules
{
    public const int NameMaxLength = 1000;

    public const string NameRequired = "Fill in the task name.";
    public const string PositionTopLevelOnly = "Only a top-level task has a position as Responsible.";
    public const string PositionNotFound = "The chosen position doesn't exist.";
    public const string PositionOtherDepartment = "The chosen position isn't in the task's department.";
    public const string NameTooLong = "The task name can be at most 1000 characters.";
    public const string SolverRequired = "Pick a solver.";
    /// <summary>One Solver per task. Older tasks keep their solvers until edited.</summary>
    public const string SolverOnlyOne = "Pick one solver.";
    public const string SectionRequired = "Pick at least one section.";
    public const string SectionMissing = "The chosen section doesn't exist.";
    public const string SectionOutsideDepartments = "The section must belong to one of the task's departments.";
    public const string CategoryMissing = "The chosen category doesn't exist.";
    public const string CategoryOutsideDepartments = "The category must belong to one of the task's departments.";
    public const string ReservationMissing = "The reserved number doesn't exist.";
    public const string ReservationUsed = "The reserved number is already used.";
    public const string ReservationElsewhere = "The reserved number belongs to another department or year.";
    public const string ReservationForSubtask = "A sub-task is numbered after its parent task and uses no reserved number.";
    public const string StartRequired = "Fill in the start date.";
    public const string DueRequired = "Fill in the deadline.";
    public const string DueBeforeStart = "The deadline can't be before the start.";
    public const string PercentRange = "Progress must be between 0 and 100 %.";
    public const string PercentFromSubtasks = "A task with sub-tasks gets its progress from them.";
    public const string InvalidPerson = "Invalid person id.";
    public const string PercentInReview = "The task is waiting for review; its progress can't change now.";
    public const string ParentNotOngoing = "A sub-task can be added or reopened only while its parent task is ongoing.";
    public const string StateByReview = "The state only switches between Ongoing and Canceled; completion is confirmed by review.";
    public const string ResponsibleBelowTopLevel = "Only a sub-task has a person as Responsible; a top-level task has a position there.";
    public const string ResponsibleRequired = "Pick the Responsible.";
    public const string SolverIsSet = "The solver is set separately: a task has exactly one.";
    public const string TagRequired = "Fill in the tag name.";
    public const string OneRolePerPerson =
        "A person can have only one role on a task: solver, coworker or informed.";

    public static string DueAfterParent(DateTime parentDue) =>
        $"The deadline can't be after the parent task's deadline ({parentDue.ToCustomFormat()}).";

    public static string StartBeforeParent(DateTime parentStart) =>
        $"The start can't be before the parent task's start ({parentStart.ToCustomFormat()}).";

    public static string DueBeforeChild(string childCode, DateTime childDue) =>
        $"The deadline can't be before sub-task {childCode.SeparateCodeForView()}'s deadline ({childDue.ToCustomFormat()}).";

    public static string StartAfterChild(string childCode, DateTime childStart) =>
        $"The start can't be after sub-task {childCode.SeparateCodeForView()}'s start ({childStart.ToCustomFormat()}).";

    public static string Backdated(DateTime earliest) =>
        $"Neither the start nor the deadline can be before {earliest.ToCustomFormat()}.";

    public static bool AreGuids(IEnumerable<string> values) => values.All(v => Guid.TryParse(v, out _));

    /// <summary>The valid GUIDs of <paramref name="values"/>, each once ("x" and "X" are the same person).
    /// Values that are not GUIDs are skipped; <see cref="AreGuids"/> reports those.</summary>
    public static List<Guid> DistinctGuids(IEnumerable<string> values)
        => values.Select(v => Guid.TryParse(v, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).Distinct().ToList();

    /// <summary>Solver, coworker and informed exclude each other; the owner is not one of them.</summary>
    public static bool RolesAreDisjoint(params IEnumerable<string>[] roles)
    {
        var seen = new HashSet<Guid>();
        foreach (var role in roles)
        {
            foreach (var guid in DistinctGuids(role))
            {
                if (!seen.Add(guid))
                    return false;
            }
        }

        return true;
    }
}
