using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;

namespace Relay.Core.Contracts.Persistence.Repositories;

public interface IAssignmentRepository
{
    Task<string?> GetAssignmentCodeById(int id);

    Task<Guid> GetAssignmentStorageKeyAsync(int assignmentId, CancellationToken ct);
    Task<Assignment> GetDetailByIdAsync(int id);

    Task<ReviewApprovers?> GetReviewApproversAsync(int id);

    Task SaveChangesAsync();
    void UpdateWithoutSave(Assignment sender);
    Task<bool> AnySubordinatesAsync(int id);
    Task<int> CountPrimaryByYearAsync(int year, int departmentId);

    Task<IReadOnlyDictionary<int, int>> GetMonthlyCompletionCountsAsync(int departmentId, int year);
    Task<int> CountSecondaryByYearAsync(int year, int departmentId);
    Task<int> CountSubordinates(int id);
    Task<int> CountYearsLateAssignmentsAsync(int year, int departmentId, int sectionId = 0);
    Task<IEnumerable<int>> GetActiveYearsAsync(int departmentId);
    Task<PagedResult<Assignment>> GetPersonalAssignments(PersonalAssignmentsFilter filters);
    Task<PagedResult<AssignmentListItem>> GetPrimaryByYearWithIncludesAsync(AssignmentGridFilters filters, AssignmentViewer viewer);
    Task<List<AssignmentListItem>> GetSubordinatesWithIncludesAsync(int id);
    Task<IEnumerable<Assignment>> GetYearsLateAssignmentsAsync(int year, int departmentId, int sectionId = 0, int pageNumber = 1, int pageSize = 10, bool applyPagination = true);
    Task<IEnumerable<Assignment>> GetFullHierarchyList(Assignment ass);
    Task<Assignment> GetAssignmentsPrimaryAssignmentAsync(int id);
    Task<bool> AnyUnclosedSubsAsync(int id);
    Task<IEnumerable<Assignment>> GetPrimaryByYearAsync(int year, int departmentId);
    Task<int> GetFirstUnusedPrimaryNumberAsync(int year, int departmentId);
    Task UpdateRangeAsync(IEnumerable<Assignment> assignments);
    Task AddRangeAsync(IEnumerable<Assignment> assignments);
    Task<int[]> GetSharedIds(int departmentId);
    Task<IEnumerable<Assignment>> SearchPrimaryByCode(string searchString, int amount);
    Task AddWithoutSaveAsync(Assignment assignment);
    Task<Assignment?> GetLastRootDirectDescendantAsync();
    Task<Assignment?> GetLastChildByIdAsync(int parentId);
    Task<Assignment?> GetSuperiorAsync(HierarchyId hierarchyPath);
    Task<bool> PrimaryExistsByNumber(short number, int departmentId, int year);

    Task<Assignment?> GetActivePrimaryByCodeAndYearAsync(string code, int year, CancellationToken ct = default);
    Task<List<PinnedAssignmentProjection>> GetPinnedAssignmentsAsync(Guid guid);
    Task<bool> IsPinnedByAsync(string userId, int assignmentId);
    Task<AssignmentHierarchyNode?> GetAssignmentHierarchyById(int id);
    Task<List<AssignmentHierarchyNode>> GetHierarchyChildrenAsync(int id);
    Task<List<int>> GetDirectChildPercentsAsync(int id);
    Task<List<Assignment>> FindAllAncestorsTrackedAsync(HierarchyId nodeId);
    Task AddAsync(Assignment assignment);
    Task<Assignment> GetByIdWithIncludesAsync(int id);
    Task UpdateAsync(Assignment assignment);
    Task<Assignment> GetByIdAsync(int id);
    Task<GetPersonalAssignmentsCountsResponse> GetPersonalAssignmentsCountsAsync(Guid personGuid);

    Task<Assignment?> TryGetByIdAsync(int id);
    Task RemoveAsync(int id);
    IAsyncEnumerable<Assignment> GetDueAssignmentsAsync(List<int> daysBefore);
    Task<bool> IsResponsiblePersonOrDeputyOfPrimaryAssignment(Guid userId, int assId);
    Task<bool> HasDirectParticipationInRootTreeAsync(int assignmentId, Guid userGuid);

    Task<int?> GetDepartmentIdAsync(int assignmentId);

    Task<int[]> GetAllIdsAsync(CancellationToken ct = default);

    void SetOriginalRowVersion(Assignment assignment, byte[] rowVersion);
    Task<List<int>> GetAllIdsAsync();
}
