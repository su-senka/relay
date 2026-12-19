using Relay.Core.Features.MyWork;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Persons.Overview;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IAssignmentRepository
{
    /// <summary>
    /// The assignments these people are responsible for that are open, or completed since
    /// <paramref name="closedSince"/>, limited to what the viewer may see. <paramref name="departmentId"/>
    /// is the department scope of the read (null: involvement only).
    /// </summary>
    Task<List<PersonWorkRow>> GetResponsibleWorkAsync(
        IReadOnlyCollection<Guid> responsibleGuids, DateTime closedSince, AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default);

    /// <summary>One person's assignments in any role, one page of them plus a count per role, limited to what the viewer may see.</summary>
    Task<PersonAssignmentPage> GetPersonInvolvementAsync(
        Guid personGuid, PersonRole? role, PersonWorkStatus status, int skip, int take, DateTime now,
        AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default);

    /// <summary>Ongoing assignments the person created (ongoing, deadline still ahead), limited to what the viewer may see.</summary>
    Task<int> CountOngoingCreatedAsync(Guid personGuid, DateTime now, AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default);

    /// <summary>
    /// The person's own saves (not the system's on their behalf) and comments from
    /// <paramref name="fromUtc"/> up to <paramref name="toUtc"/>, on tasks the viewer may see.
    /// </summary>
    Task<PersonActivityStamps> GetActivityStampsAsync(
        Guid personGuid, DateTime fromUtc, DateTime toUtc, AssignmentVisibilityContext visibility, int? departmentId, CancellationToken ct = default);

    Task<string?> GetAssignmentCodeById(int id);

    Task<Guid> GetAssignmentStorageKeyAsync(int assignmentId, CancellationToken ct);
    Task<Assignment> GetDetailByIdAsync(int id);

    /// <summary>True when the assignment exists and passes the visibility rule for <paramref name="visibility"/>.</summary>
    Task<bool> IsVisibleAsync(int id, AssignmentVisibilityContext visibility);

    /// <summary>Which of <paramref name="ids"/> the reader may open (the rule of <see cref="IsVisibleAsync"/>, in one read).</summary>
    Task<HashSet<int>> GetVisibleIdsAsync(
        IReadOnlyCollection<int> ids, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    Task<ReviewApprovers?> GetReviewApproversAsync(int id);
    /// <summary>How many Solvers the assignment has now (0 when it does not exist).</summary>
    Task<int> CountSolversAsync(int id);
    /// <summary>Whether the assignment has live sub-tasks: the ones its % is computed from.</summary>
    Task<bool> HasChildrenAsync(int id);
    /// <summary>Whether a sub-task is still Ongoing or In review, i.e. neither Completed nor Canceled.</summary>
    Task<bool> AnyOpenSubordinatesAsync(int id);
    /// <summary>The stored % (null when the assignment does not exist).</summary>
    Task<int?> GetPercentFinishedAsync(int id);

    Task SaveChangesAsync();
    void UpdateWithoutSave(Assignment sender);
    Task<bool> AnySubordinatesAsync(int id, AssignmentVisibilityContext visibility);
    Task<int> CountPrimaryByYearAsync(int year, int departmentId, AssignmentVisibilityContext visibility);

    Task<IReadOnlyDictionary<int, int>> GetMonthlyCompletionCountsAsync(int departmentId, int year, AssignmentVisibilityContext visibility);
    Task<IReadOnlyDictionary<int, int>> GetMonthlyCreationCountsAsync(int departmentId, int year, AssignmentVisibilityContext visibility);
    Task<int> CountSecondaryByYearAsync(int year, int departmentId, AssignmentVisibilityContext visibility);
    Task<int> CountSubordinates(int id, AssignmentVisibilityContext visibility);
    Task<int> CountYearsLateAssignmentsAsync(int year, int departmentId, AssignmentVisibilityContext visibility, int sectionId = 0);
    Task<IEnumerable<int>> GetActiveYearsAsync(int departmentId, AssignmentVisibilityContext visibility);
    /// <param name="visibility">The reader; decides whether attachment names are searched (SEC-18). Null searches none.</param>
    Task<PagedResult<Assignment>> GetPersonalAssignments(PersonalAssignmentsFilter filters, AssignmentVisibilityContext? visibility = null);
    Task<PagedResult<AssignmentListItem>> GetPrimaryByYearWithIncludesAsync(AssignmentGridFilters filters, AssignmentVisibilityContext visibility);

    /// <summary>Counts per state for the list filters, ignoring the state filter and paging.</summary>
    Task<AssignmentStateCounts> GetStateCountsAsync(AssignmentGridFilters filters, AssignmentVisibilityContext visibility, CancellationToken ct = default);
    Task<IReadOnlyDictionary<int, AssignmentStateCounts>> GetSectionStateCountsAsync(int departmentId, int year, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>
    /// The rows of the list filters for export, in list order, at most <paramref name="maxRows"/>.
    /// <paramref name="ids"/> narrows to a selection. With <paramref name="includeSubAssignments"/>,
    /// each row is followed by its visible descendants in hierarchy order.
    /// </summary>
    Task<List<Assignment>> GetForExportAsync(
        AssignmentGridFilters filters,
        AssignmentVisibilityContext visibility,
        bool includeSubAssignments,
        IReadOnlyCollection<int>? ids,
        int maxRows,
        CancellationToken ct = default);
    Task<List<AssignmentListItem>> GetSubordinatesWithIncludesAsync(int id, AssignmentVisibilityContext visibility);

    /// <summary>The direct children of each of <paramref name="parentIds"/> the reader may see, in number order.</summary>
    Task<List<AssignmentListItem>> GetChildrenOfAsync(
        IReadOnlyCollection<int> parentIds, int? departmentId, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>The task list's tree of matches: the list's filters at every level, paged by tree.</summary>
    Task<AssignmentTreePage> GetGridTreeAsync(
        AssignmentGridFilters filters, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>
    /// Personal view's tree of matches. An ancestor the reader could not open as a detail is a
    /// placeholder.
    /// </summary>
    Task<AssignmentTreePage> GetPersonalTreeAsync(
        PersonalAssignmentsFilter filters, AssignmentVisibilityContext visibility, CancellationToken ct = default);
    Task<IEnumerable<Assignment>> GetFullHierarchyList(Assignment ass);
    Task<Assignment> GetAssignmentsPrimaryAssignmentAsync(int id);
    Task<IEnumerable<Assignment>> GetPrimaryByYearAsync(int year, int departmentId, AssignmentVisibilityContext visibility);
    /// <summary>
    /// The lowest top-level number of the department and year that no live task holds and no reservation
    /// keeps; <paramref name="alsoTaken"/> adds numbers handed out but not yet saved.
    /// </summary>
    Task<int> GetFirstUnusedPrimaryNumberAsync(int year, int departmentId, IReadOnlyCollection<int>? alsoTaken = null);
    Task UpdateRangeAsync(IEnumerable<Assignment> assignments);
    Task AddRangeAsync(IEnumerable<Assignment> assignments);
    Task<IEnumerable<Assignment>> SearchPrimaryByCode(string searchString, int amount, AssignmentVisibilityContext visibility);
    Task AddWithoutSaveAsync(Assignment assignment);
    Task<Assignment?> GetLastRootDirectDescendantAsync();
    /// <summary>
    /// The N of every live assignment coded exactly "{code} N" (one more segment), wherever it sits:
    /// what IX_Assignments_Code checks, so a transferred assignment that kept its code counts too.
    /// </summary>
    Task<List<int>> GetNumbersUnderCodeAsync(string code);

    /// <summary>Dates of one live assignment, or null; read untracked for validation.</summary>
    Task<AssignmentSchedule?> GetScheduleAsync(int id);

    /// <summary>Dates of the live direct children; the parent's dates must still contain them.</summary>
    Task<List<AssignmentSchedule>> GetChildSchedulesAsync(int parentId);
    /// <summary>The Solver now (null when none); with several from before the one-Solver rule, the first.</summary>
    Task<Guid?> GetSolverGuidAsync(int id);
    /// <summary>Ids of the live direct children whose Responsible is <paramref name="ownerGuid"/>.</summary>
    Task<List<int>> GetChildIdsOwnedByAsync(int parentId, Guid ownerGuid);
    Task<Assignment?> GetLastChildByIdAsync(int parentId);
    Task<Assignment?> GetSuperiorAsync(HierarchyId hierarchyPath);

    /// <summary>The live next-year copy of a transferred assignment, or null when it has none (any more).</summary>
    Task<Assignment?> GetTransferredCopyAsync(int originId, CancellationToken ct = default);
    Task<List<PinnedAssignmentProjection>> GetPinnedAssignmentsAsync(Guid guid, AssignmentVisibilityContext visibility);
    Task<bool> IsPinnedByAsync(string userId, int assignmentId);
    Task<AssignmentHierarchyNode?> GetAssignmentHierarchyById(int id, AssignmentVisibilityContext visibility);
    Task<List<AssignmentHierarchyNode>> GetHierarchyChildrenAsync(int id, AssignmentVisibilityContext visibility);
    Task<List<int>> GetDirectChildPercentsAsync(int id);
    Task<List<Assignment>> FindAllAncestorsTrackedAsync(HierarchyId nodeId);

    /// <summary>Ongoing and In review descendants at any depth, tracked: what a cancel cascades to.</summary>
    Task<List<Assignment>> GetOpenDescendantsTrackedAsync(HierarchyId nodeId);

    /// <summary>The node and every live descendant, tracked: what a delete soft-deletes.</summary>
    Task<List<Assignment>> GetSubtreeTrackedAsync(HierarchyId rootPath);

    /// <summary>
    /// How many live tasks sit below <paramref name="ids"/>, not counting the given ids themselves
    /// (a sub-task selected together with its parent is counted once, as itself).
    /// </summary>
    Task<int> CountLiveDescendantsAsync(IReadOnlyCollection<int> ids, CancellationToken ct = default);

    /// <summary>How many open descendants a cancel would carry along, for the confirmation.</summary>
    Task<int> CountOpenDescendantsAsync(int id);

    /// <summary>Everything the cancel of <paramref name="ancestorId"/> canceled, tracked: what its reopen restores.</summary>
    Task<List<Assignment>> GetCanceledByAncestorTrackedAsync(int ancestorId);

    /// <summary>
    /// Of the codes a task's history names, those the viewer may not open: sub-tasks of
    /// <paramref name="assignmentId"/> (deleted ones too) and its ancestors. History keeps codes, not
    /// Ids; the tree makes a code unambiguous. A code with no row is not hidden: a task that never
    /// existed here was never locked.
    /// </summary>
    Task<(IReadOnlySet<string> Children, IReadOnlySet<string> Ancestors)> HiddenRelatedCodesAsync(
        int assignmentId, IReadOnlyCollection<string> childCodes, IReadOnlyCollection<string> ancestorCodes,
        AssignmentVisibilityContext visibility);

    /// <summary>
    /// Whether a given person - not the caller - may open the assignment, for what a notice to them
    /// names. Admin lock bypass is not applied (fails closed: an admin is told less, not more).
    /// </summary>
    Task<bool> IsVisibleToPersonAsync(int assignmentId, Guid personGuid, CancellationToken ct = default);

    Task<State?> GetStateAsync(int id);

    /// <summary>The tasks with their people and per-user notification switches, read-only.</summary>
    Task<List<Assignment>> GetForNotificationAsync(IReadOnlyCollection<int> ids);
    Task AddAsync(Assignment assignment);
    Task<Assignment> GetByIdWithIncludesAsync(int id);
    Task UpdateAsync(Assignment assignment);
    Task<Assignment> GetByIdAsync(int id);
    Task<GetPersonalAssignmentsCountsResponse> GetPersonalAssignmentsCountsAsync(Guid personGuid, int? year = null);

    /// <summary>Personal view's tiles: the list's filters and search, without its state and role.</summary>
    Task<GetPersonalAssignmentsCountsResponse> GetPersonalAssignmentsCountsAsync(PersonalAssignmentsFilter filter, AssignmentVisibilityContext? visibility = null);

    Task<Assignment?> TryGetByIdAsync(int id);
    /// <summary>
    /// Ongoing assignments whose deadline date is after <paramref name="fromExclusive"/> up to and including
    /// <paramref name="toInclusive"/>, with their people.
    /// </summary>
    Task<List<Assignment>> GetAssignmentsDueBetweenAsync(DateOnly fromExclusive, DateOnly toInclusive);
    /// <summary>
    /// True when the user is a Solver (or their deputy) of the assignment's root task, or the
    /// current holder of the root's position holder function or that holder's deputy.
    /// </summary>
    Task<bool> IsRootSolverOrFunctionHolderAsync(Guid userId, int assId);
    Task<bool> HasDirectParticipationInRootTreeAsync(int assignmentId, Guid userGuid);

    // --- Locked assignments ---------------------------------------------------------------

    Task<AssignmentVisibilityContext> LoadVisibilityContextAsync(
        AssignmentViewer viewer, CancellationToken ct = default);

    Task<bool> IsUnderLockAsync(int assignmentId, CancellationToken ct = default);

    Task<bool> HasDirectParticipationInAncestorChainAsync(
        int assignmentId, Guid userGuid, CancellationToken ct = default);

    Task<HashSet<Guid>> GetLockRetainedViewersAsync(HierarchyId rootPath, CancellationToken ct = default);

    Task<int> PurgeLockedSubtreeSubscriptionsAsync(
        HierarchyId rootPath, IReadOnlySet<Guid> retained, CancellationToken ct = default);

    Task<int> CountViewersLosingVisibilityAsync(HierarchyId rootPath, CancellationToken ct = default);

    Task<int?> GetDepartmentIdAsync(int assignmentId);
    /// <summary>Every department the assignment is in: the primary one and those it is shared with.</summary>
    Task<List<int>> GetAllDepartmentIdsAsync(int assignmentId);

    Task<int[]> GetAllIdsAsync(CancellationToken ct = default);

    void SetOriginalRowVersion(Assignment assignment, byte[] rowVersion);
    Task<List<int>> GetAllIdsAsync();

    // "Related to" links. A link with a soft-deleted end does not exist
    // for any of these.

    Task<AssignmentLink?> GetLinkAsync(int linkId, CancellationToken ct = default);

    Task<bool> LinkExistsAsync(int oneId, int otherId, CancellationToken ct = default);

    void AddLink(AssignmentLink link);

    void RemoveLink(AssignmentLink link);

    /// <summary>The assignment's links, newest first; an end the viewer may not open is a stub.</summary>
    Task<List<LinkedAssignment>> GetLinksAsync(int assignmentId, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>How many links each of these assignments has (absent: none), stubs included.</summary>
    Task<Dictionary<int, int>> CountLinksAsync(IReadOnlyCollection<int> assignmentIds, CancellationToken ct = default);

    /// <summary>Every link touching these assignments, as (one of them, the other end).</summary>
    Task<List<(int AssignmentId, int OtherId)>> GetLinkEndsAsync(IReadOnlyCollection<int> assignmentIds, CancellationToken ct = default);

    /// <summary>Of these ids, the ones the viewer may not open, deleted ones included.</summary>
    Task<IReadOnlySet<int>> HiddenAmongAsync(IReadOnlyCollection<int> assignmentIds, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>
    /// Tasks to link to <paramref name="assignmentId"/>: by name or number, any level, department and
    /// year, visible to the viewer, not the task itself nor one already linked to it.
    /// </summary>
    Task<List<LinkCandidate>> SearchLinkCandidatesAsync(
        int assignmentId, string term, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>
    /// Tasks a `#` reference may point at: by name or number, any level and year
    /// the viewer may open, of <paramref name="departmentIds"/> (owned or shared in; null = any department). A code equal
    /// to the term first, then one starting with it, then the rest.
    /// </summary>
    Task<List<LinkCandidate>> SearchVisibleAsync(
        string term, int take, IReadOnlyCollection<int> excludeIds, IReadOnlySet<int>? departmentIds,
        AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>
    /// Of these ids, the ones the viewer may open, with what their `#` chips show;
    /// with <paramref name="departmentIds"/>, only tasks of those departments (owned or shared in).
    /// </summary>
    Task<List<AssignmentRefRow>> GetAssignmentRefsAsync(
        IReadOnlyCollection<int> ids, AssignmentVisibilityContext visibility, CancellationToken ct = default,
        IReadOnlySet<int>? departmentIds = null);

    // My work. Every read takes the chosen year and the viewer's
    // visibility, so a task the person may no longer open is in no block.

    /// <summary>
    /// Notes that the person opened the task, at most once per <see cref="AssignmentView.Throttle"/>,
    /// keeping their newest <see cref="AssignmentView.KeptPerPerson"/>. Saves at once.
    /// </summary>
    Task RecordViewAsync(Guid personGuid, int assignmentId, DateTime nowUtc, CancellationToken ct = default);

    /// <summary>"My work in progress": Ongoing where the person is Solver or Coworker, earliest deadline first.</summary>
    Task<MyWorkTaskPage> GetMyOpenWorkAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>"Waiting for me": In review where the person is a named approver (<see cref="ReviewApprovers.NamedApprover"/>).</summary>
    Task<MyWorkTaskPage> GetAwaitingMyApprovalAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>"Viewed": the tasks the person opened, last opened first.</summary>
    Task<List<MyWorkRecent>> GetRecentlyViewedAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>"Edited by me": the tasks the person changed (not the system on their behalf), last changed first.</summary>
    Task<List<MyWorkRecent>> GetRecentlyChangedByAsync(
        Guid personGuid, int year, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>
    /// "Activity": saves by other people (not the system) since <paramref name="sinceUtc"/> on tasks
    /// the person is involved in (<see cref="AssignmentVisibility.InvolvedIn"/>), newest first.
    /// </summary>
    Task<List<ActivityChange>> GetActivityChangesAsync(
        Guid personGuid, int year, DateTime sinceUtc, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>"Activity": comments by other people since <paramref name="sinceUtc"/> on the same tasks, newest first.</summary>
    Task<List<ActivityComment>> GetActivityCommentsAsync(
        Guid personGuid, int year, DateTime sinceUtc, int take, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    /// <summary>"Pinned" of the year, in number order.</summary>
    Task<List<MyWorkTask>> GetPinnedTasksAsync(
        Guid personGuid, int year, AssignmentVisibilityContext visibility, CancellationToken ct = default);
}
