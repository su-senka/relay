using Microsoft.EntityFrameworkCore;
using Relay.Core.Common.Extensions;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Exceptions;
using Relay.Core.Features.Assignments.Models;
using Relay.Infra.Extensions;
using Relay.Infra.Persistence.Context;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.GetPersonalAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListAssignments;
using Relay.Core.Features.Assignments.Contracts.Queries.ListPersonalAssignments;

namespace Relay.Infra.Persistence.Repositories;

public class AssignmentRepository(RelayContext context) : IAssignmentRepository
{
    public async Task<List<AssignmentListItem>> GetSubordinatesWithIncludesAsync(int id)
    {
        var query = context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.Parent)
            .Include(x => x.Category)
            .Include(x => x.Sections)
            .Include(x => x.Comments)
            .Include(x => x.Attachments)
            .Where(x => x.ParentId == id)
            .AsQueryable();

        var result = await query.ToListAsync();

        var resultIds = result.Select(x => x.Id).ToList();
        var idsWithChildren = await context.Assignments
            .Where(x => x.ParentId != null && resultIds.Contains(x.ParentId.Value))
            .Select(x => x.ParentId!.Value)
            .Distinct()
            .ToListAsync();

        return result
            .Select(a => new AssignmentListItem(a, idsWithChildren.Contains(a.Id)))
            .ToList();
    }

    public async Task<PagedResult<Assignment>> GetPersonalAssignments(PersonalAssignmentsFilter filtersDto)
    {
        var query = context.Assignments
                .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
                .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
                .Include(x => x.Category)
                .Include(x => x.Sections)
                .Include(x => x.Comments)
                .Include(x => x.Attachments)
                .AsSplitQuery()
                .AsNoTracking()
        .AsQueryable();

        query = ApplyPersonalFilters(query, filtersDto);

        var totalCount = await query.CountAsync();
        var resultItems = await query.Skip(filtersDto.Skip).Take(filtersDto.Take).ToListAsync();
        return new PagedResult<Assignment>
        {
            Items = resultItems,
            TotalCount = totalCount,
            PageSize = filtersDto.Take,
            PageNumber = filtersDto.Skip / filtersDto.Take + 1
        };
    }

    public async Task<PagedResult<AssignmentListItem>> GetPrimaryByYearWithIncludesAsync(AssignmentGridFilters filters, AssignmentViewer viewer)
    {
        var query = context.Assignments
                .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
                .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
                .Include(x => x.Parent)
                .Include(x => x.Category)
                .Include(x => x.Sections)
                .Include(x => x.Comments)
                .Include(x => x.Attachments)
                .AsSplitQuery()
                .AsNoTracking()
                .AsQueryable();

        query = ApplyInitialFilters(filters.Year, filters.DepartmentId, viewer, query);
        query = ApplyGlobalFilters(filters.IsGlobalSearch, query);
        query = ApplyFilters(filters, query);
        query = ApplyOrder(query, filters.SortBy, filters.SortDescending);

        var totalCount = await query.CountAsync();
        var resultItems = await query.Skip(filters.Skip).Take(filters.Take).ToListAsync();

        var resultIds = resultItems.Select(x => x.Id).ToList();
        var idsWithChildren = await context.Assignments
            .Where(x => x.ParentId != null && resultIds.Contains(x.ParentId.Value))
            .Select(x => x.ParentId!.Value)
            .Distinct()
            .ToListAsync();
        var items = resultItems
            .Select(a => new AssignmentListItem(a, idsWithChildren.Contains(a.Id)))
            .ToList();

        return new PagedResult<AssignmentListItem>
        {
            Items = items,
            TotalCount = totalCount,
            PageSize = filters.Take,
            PageNumber = filters.Skip / filters.Take + 1
        };
    }

    private IQueryable<Assignment> ApplyPersonalFilters(IQueryable<Assignment> query, PersonalAssignmentsFilter filtersDto)
    {
        query = query.Where(AssignmentVisibility.InvolvedIn(filtersDto.PersonGuid));
        query = query.Where(x => x.Year == filtersDto.YearFilter);
        query = FilterByCode(filtersDto.CodeSearchValue, query);
        query = FilterByName(filtersDto.NameSearchValue, query);
        query = FilterByStates(filtersDto.SelectedStates, query);
        query = FilterBySections(filtersDto.SelectedSectionIds, query);
        query = FilterByCategories(filtersDto.SelectedCategoryIds, query);
        query = FilterBySolver(filtersDto.SelectedSolverGuid ?? null, query);
        query = FilterByCoworker(filtersDto.SelectedCoworkerGuid ?? null, query);
        query = FilterByDateCompleted(filtersDto.DateCompletedFrom ?? null, filtersDto.DateCompletedTo ?? null, query);
        query = FilterByDescription(filtersDto.DescriptionSearchValue, query);
        if (filtersDto.SelectedTags != null)
        {
            query = FilterByTags(filtersDto.SelectedTags.ToList(), query);
        }

        if (filtersDto.AssignmentParticipation != null)
        {
            query = FilterByParticipation(filtersDto, query);
        }

        query = ApplyOrder(query);
        return query;
    }
    private IQueryable<Assignment> ApplyInitialFilters(int year, int departmentId, AssignmentViewer viewer, IQueryable<Assignment> query)
    {
        query = query.Where(x => x.Year == year);

        query = viewer.HasDepartmentScope
            ? query.Where(x => x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
            : query.Where(AssignmentVisibility.InvolvedIn(viewer.UserGuid));

        return query;
    }

    private IQueryable<Assignment> ApplyOrder(
        IQueryable<Assignment> query,
        ListAssignmentsSortField? sortBy = null,
        bool descending = false)
    {
        if (sortBy is null)
            return query.OrderByDescending(x => x.AssignmentDepartments.Count).ThenBy(x => x.Code);

        IOrderedQueryable<Assignment> ordered = sortBy switch
        {
            ListAssignmentsSortField.Name =>
                descending ? query.OrderByDescending(x => x.Name) : query.OrderBy(x => x.Name),
            ListAssignmentsSortField.DateStarted =>
                descending ? query.OrderByDescending(x => x.DateStarted) : query.OrderBy(x => x.DateStarted),
            ListAssignmentsSortField.DateOfExpectedCompletion =>
                descending ? query.OrderByDescending(x => x.DateOfExpectedCompletion) : query.OrderBy(x => x.DateOfExpectedCompletion),
            ListAssignmentsSortField.PercentFinished =>
                descending ? query.OrderByDescending(x => x.PercentFinished) : query.OrderBy(x => x.PercentFinished),
            ListAssignmentsSortField.State =>
                descending ? query.OrderByDescending(x => x.State) : query.OrderBy(x => x.State),
            _ => descending ? query.OrderByDescending(x => x.Code) : query.OrderBy(x => x.Code),
        };

        return ordered.ThenBy(x => x.Code);
    }

    private IQueryable<Assignment> ApplyGlobalFilters(bool isGlobalSearch, IQueryable<Assignment> query)
    {
        switch (isGlobalSearch)
        {
            case true:
                break;
            case false:
                query = query.Where(x => x.ParentId == null);
                break;
        }

        return query;
    }

    private IQueryable<Assignment> ApplyFilters(AssignmentGridFilters filters, IQueryable<Assignment> query)
    {
        query = FilterByCode(filters.Code, query);
        query = FilterByName(filters.Name, query);
        query = FilterByStates(filters.States, query);
        query = FilterBySections(filters.Sections, query);
        query = FilterByCategories(filters.Categories, query);
        query = FilterBySolver(filters.Solver, query);
        query = FilterByCoworker(filters.Coworker, query);
        query = FilterByDateCompleted(filters.DateCompletedFrom, filters.DateCompletedTo, query);
        query = FilterByDescription(filters.Description, query);
        query = FilterByTags(filters.TagIds, query);

        return query;
    }

    private IQueryable<Assignment> FilterByTags(List<int> tagIds, IQueryable<Assignment> query)
    {
        if (tagIds.Count == 0)
            return query;

        query = query
            .Where(a => a.Tags.Any(tag => tagIds.Contains(tag.Id)));

        return query;
    }

    private IQueryable<Assignment> FilterByDescription(string? description, IQueryable<Assignment> query)
    {
        if (string.IsNullOrEmpty(description))
            return query;

        query = query
            .Where(a => EF.Functions.Collate(a.Description, "Czech_CI_AS").Contains(description));

        return query;
    }

    private IQueryable<Assignment> FilterByDateCompleted(DateTime? dateCompletedFrom, DateTime? dateCompletedTo, IQueryable<Assignment> query)
    {
        if (dateCompletedFrom.HasValue)
        {
            query = query.Where(x => x.DateOfExpectedCompletion.Date >= dateCompletedFrom.Value.Date);
        }

        if (dateCompletedTo.HasValue)
        {
            query = query.Where(x => x.DateOfExpectedCompletion.Date <= dateCompletedTo.Value.Date);
        }

        return query;
    }

    private IQueryable<Assignment> FilterByCoworker(string? selectedCoworker, IQueryable<Assignment> query)
    {
        if (selectedCoworker is not null)
        {
            query = query.Where(x => x.AssignmentPeople.Any(person => person.Relationship == Relationship.Coworker && person.PersonGuid == new Guid(selectedCoworker)));
        }
        return query;
    }

    private IQueryable<Assignment> FilterBySolver(string? selectedSolver, IQueryable<Assignment> query)
    {
        if (selectedSolver is not null)
        {
            query = query.Where(x => x.AssignmentPeople.Any(person => person.Relationship == Relationship.Solver && person.PersonGuid == new Guid(selectedSolver)));
        }
        return query;
    }

    private IQueryable<Assignment> FilterByCategories(List<int>? selectedCategories, IQueryable<Assignment> query)
    {
        if (selectedCategories is null || selectedCategories.Count == 0)
            return query;

        query = query.Where(x => x.CategoryId != null && selectedCategories.Contains(x.CategoryId.Value));
        return query;
    }

    private IQueryable<Assignment> FilterBySections(List<int>? selectedSections, IQueryable<Assignment> query)
    {
        if (selectedSections is null || selectedSections.Count == 0)
            return query;

        query = query.Where(x => x.Sections.Any(section => selectedSections.Contains(section.Id)));
        return query;
    }

    private IQueryable<Assignment> FilterByStates(List<ListAssignmentsRequestState>? selectedStates, IQueryable<Assignment> query)
    {
        if (selectedStates is null || selectedStates.Count == 0)
            return query;

        var concreteStates = selectedStates
            .Where(s => s != ListAssignmentsRequestState.Overdue)
            .Select(s => (State)s)
            .ToList();
        var includeOverdue = selectedStates.Contains(ListAssignmentsRequestState.Overdue);

        query = query.Where(x =>
            concreteStates.Contains(x.State) ||
            (includeOverdue && x.State == State.Ongoing && x.DateOfExpectedCompletion <= DateTime.Now));

        return query;
    }

    private IQueryable<Assignment> FilterByName(string nameSearchValue, IQueryable<Assignment> query)
    {
        if (nameSearchValue != "_")
        {
            query = query.Where(x => x.Name.ToLower().Contains(nameSearchValue.ToLower()));
        }
        return query;
    }

    private IQueryable<Assignment> FilterByCode(string codeSearchValue, IQueryable<Assignment> query)
    {
        if (codeSearchValue != "_")
        {
            var value = codeSearchValue.PrepareForComparison();
            query = query.Where(x => x.Code.ToString().Contains(value));
        }
        return query;
    }

    private IQueryable<Assignment> FilterByParticipation(PersonalAssignmentsFilter filtersDto, IQueryable<Assignment> query)
    {
        switch (filtersDto.AssignmentParticipation)
        {
            case AssignmentParticipation.Informed:
            {
                query = query.Where(x => x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Informed) && (ap.PersonGuid == filtersDto.PersonGuid)));
                break;
            }
            case AssignmentParticipation.Coworking:
            {
                query = query.Where(x => x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Coworker) && (ap.PersonGuid == filtersDto.PersonGuid)));
                break;
            }
            case AssignmentParticipation.Responsible:
            {
                query = query.Where(x => x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Solver) && (ap.PersonGuid == filtersDto.PersonGuid)));
                break;
            }
            case AssignmentParticipation.Created:
            {
                query = query.Where(x => x.CreatedByGuid == filtersDto.PersonGuid);
                break;
            }
        }

        return query;
    }

    public async Task<IEnumerable<Assignment>> GetPrimaryByYearAsync(int year, int departmentId)
    {
        var results = await context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.UsedReservations)
            .Where(x => x.ParentId == null && x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
            .OrderBy(x => x.Code)
            .ToListAsync();

        return results;
    }

    public async Task<GetPersonalAssignmentsCountsResponse> GetPersonalAssignmentsCountsAsync(Guid personGuid)
    {
        var dateToday = DateTime.Now;
        var result = await context.Assignments
            .GroupBy(x => 1)
            .Select(g => new GetPersonalAssignmentsCountsResponse
            {
                TotalCount = g.Count(x => (x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid))),
                TotalCompleted = g.Count(x => x.State == State.Completed && (x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid))),
                TotalOngoing = g.Count(x => x.State == State.Ongoing && (x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid))),
                TotalOverdue = g.Count(x => (x.DateOfExpectedCompletion <= dateToday) && (x.State == State.Ongoing) && (x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid))),
                TotalCanceled = g.Count(x => x.State == State.Canceled && (x.AssignmentPeople.Any(ap => ap.PersonGuid == personGuid))),
                InformedTotalCount = g.Count(x => (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Informed) && ap.PersonGuid == personGuid))),
                InformedCompletedCount = g.Count(x => (x.State == State.Completed) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Informed) && ap.PersonGuid == personGuid))),
                InformedOngoingCount = g.Count(x => (x.State == State.Ongoing) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Informed) && ap.PersonGuid == personGuid))),
                InformedOverdueCount = g.Count(x => (x.DateOfExpectedCompletion <= dateToday) && (x.State == State.Ongoing) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Informed) && ap.PersonGuid == personGuid))),
                InformedCanceledCount = g.Count(x => (x.State == State.Canceled) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Informed) && ap.PersonGuid == personGuid))),
                CoworkingTotalCount = g.Count(x => (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Coworker) && ap.PersonGuid == personGuid))),
                CoworkingCompletedCount = g.Count(x => (x.State == State.Completed) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Coworker) && ap.PersonGuid == personGuid))),
                CoworkingOngoingCount = g.Count(x => (x.State == State.Ongoing) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Coworker) && ap.PersonGuid == personGuid))),
                CoworkingOverdueCount = g.Count(x => (x.DateOfExpectedCompletion <= dateToday) && (x.State == State.Ongoing) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Coworker) && ap.PersonGuid == personGuid))),
                CoworkingCanceledCount = g.Count(x => (x.State == State.Canceled) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Coworker) && ap.PersonGuid == personGuid))),
                ResponsibleTotalCount = g.Count(x => (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Solver) && ap.PersonGuid == personGuid))),
                ResponsibleCompletedCount = g.Count(x => (x.State == State.Completed) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Solver) && ap.PersonGuid == personGuid))),
                ResponsibleOngoingCount = g.Count(x => (x.State == State.Ongoing) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Solver) && ap.PersonGuid == personGuid))),
                ResponsibleOverdueCount = g.Count(x => (x.DateOfExpectedCompletion <= dateToday) && (x.State == State.Ongoing) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Solver) && ap.PersonGuid == personGuid))),
                ResponsibleCanceledCount = g.Count(x => (x.State == State.Canceled) && (x.AssignmentPeople.Any(ap => (ap.Relationship == Relationship.Solver) && ap.PersonGuid == personGuid))),
                CreatedTotalCount = g.Count(x => (x.CreatedByGuid == personGuid)),
                CreatedCompletedCount = g.Count(x => (x.State == State.Completed) && (x.CreatedByGuid == personGuid)),
                CreatedOngoingCount = g.Count(x => (x.State == State.Ongoing) && (x.CreatedByGuid == personGuid)),
                CreatedOverdueCount = g.Count(x => (x.DateOfExpectedCompletion <= dateToday) && (x.State == State.Ongoing) && (x.CreatedByGuid == personGuid)),
                CreatedCanceledCount = g.Count(x => (x.State == State.Canceled) && (x.CreatedByGuid == personGuid)),
            }).FirstOrDefaultAsync();

        return result ?? throw new InvalidOperationException();
    }
    public async Task<bool> AnySubordinatesAsync(int id)
    {
        var query = context.Assignments.AsQueryable();

        return await query.AnyAsync(x => x.ParentId == id && x.State == State.Ongoing);
    }

    public async Task<int> CountPrimaryByYearAsync(int year, int departmentId) => await context.Assignments
        .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
        .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
        .Where(x => x.Parent == null && x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
        .CountAsync();

    public async Task<int> CountSubordinates(int id) => await context.Assignments.Where(x => x.ParentId == id).CountAsync();

    public async Task<IReadOnlyDictionary<int, int>> GetMonthlyCompletionCountsAsync(int departmentId, int year)
    {
        var grouped = await context.Assignments
            .Where(x => x.Year == year
                        && x.AssignmentDepartments.Any(u => u.DepartmentId == departmentId)
                        && x.State == State.Completed
                        && x.DateClosed != null)
            .GroupBy(x => x.DateClosed!.Value.Month)
            .Select(g => new { Month = g.Key, Count = g.Count() })
            .ToListAsync();

        return grouped.ToDictionary(g => g.Month, g => g.Count);
    }

    public async Task<Assignment> GetByIdAsync(int id)
    {
        var query = context.Assignments
            .AsTracking()
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.CreatedBy)
            .Include(x => x.TransferedFrom)
            .AsQueryable();

        var result = await query.SingleAsync(x => x.Id == id);

        return result;
    }

    public async Task<Assignment?> TryGetByIdAsync(int id)
    {
        return await context.Assignments
            .AsTracking()
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.CreatedBy)
            .Include(x => x.TransferedFrom)
            .SingleOrDefaultAsync(x => x.Id == id);
    }

    public async Task<Assignment> GetByIdWithIncludesAsync(int id)
    {
        var query = context.Assignments
                .AsTracking()
                .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
                .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department).ThenInclude(x => x.Admins)
                .Include(x => x.Parent)
                .Include(x => x.Category)
                .Include(x => x.Sections)
                .Include(x => x.Comments)
                .Include(x => x.Attachments)
                .Include(x => x.UsedReservations)
                .Include(x => x.TransferedFrom)
                .Include(x => x.Tags)
                .AsQueryable();

        var result = await query.SingleAsync(x => x.Id == id);

        return result;
    }

    public async Task AddAsync(Assignment sender)
    {
        await context.Assignments.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    public async Task RemoveAsync(int id)
    {
        var assignment = await context.Assignments.FindAsync(id);
        if (assignment != null)
        {
            context.Assignments.Remove(assignment);
        }
    }

    public Task UpdateAsync(Assignment sender)
    {
        if (context.Entry(sender).State == EntityState.Detached)
        {
            context.Assignments.Attach(sender);
        }

        return Task.CompletedTask;
    }

    public void UpdateWithoutSave(Assignment sender) => context.Assignments.Update(sender);

    public async Task SaveChangesAsync()
    {
        await context.SaveChangesAsync();
    }

    public async Task<IEnumerable<int>> GetActiveYearsAsync(int departmentId) => await context.Assignments
        .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
        .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
        .Where(x => x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
        .Select(x => x.Year)
        .Distinct()
        .ToListAsync();

    public async Task<int> CountSecondaryByYearAsync(int year, int departmentId)
    {
        var count = await context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Where(x => x.Parent != null && x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId))
            .CountAsync();

        return count;
    }

    public async Task<IEnumerable<Assignment>> GetYearsLateAssignmentsAsync(int year, int departmentId, int sectionId = 0, int pageNumber = 1, int pageSize = 10, bool applyPagination = true)
    {
        var query = context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.Category)
            .Include(x => x.Sections)
            .Where(x => x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId) && x.DateOfExpectedCompletion.Date < DateTime.Today && x.State == State.Ongoing)
            .AsQueryable();

        if (sectionId != 0)
        {
            query = query.Where(x => x.Sections.Any(y => y.Id == sectionId));
        }

        if (applyPagination)
        {
            query = query.Skip((pageNumber - 1) * pageSize).Take(pageSize);
        }

        return await query.ToListAsync();
    }

    public async Task<int> CountYearsLateAssignmentsAsync(int year, int departmentId, int sectionId = 0)
    {
        var query = context.Assignments
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Where(x => x.Year == year && x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId) && x.DateOfExpectedCompletion.Date < DateTime.Today && x.State == State.Ongoing)
            .AsQueryable();

        if (sectionId != 0)
        {
            query = query.Where(x => x.Sections.Any(y => y.Id == sectionId));
        }

        return await query.CountAsync();
    }

    public async Task<IEnumerable<Assignment>> GetFullHierarchyList(Assignment root)
    {
        var hierarchy = await context.Assignments
            .Include(x => x.AssignmentPeople)
            .Where(x => x.HierarchyPath.IsDescendantOf(root.HierarchyPath))
            .ToListAsync();

        return hierarchy;
    }

    public async Task<Assignment> GetAssignmentsPrimaryAssignmentAsync(int id)
    {
        var ass = await GetByIdAsync(id);
        var root = await context.Assignments
            .Include(x => x.AssignmentPeople)
            .Where(x => x.HierarchyPath.GetAncestor(1) == HierarchyId.GetRoot())
            .SingleOrDefaultAsync(x =>
                ass.HierarchyPath.IsDescendantOf(x.HierarchyPath));

        return root ?? throw new ArgumentNullException(nameof(root));
    }

    public async Task<bool> AnyUnclosedSubsAsync(int id) => await context.Assignments
        .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
        .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
        .Include(x => x.Subordinates)
        .AnyAsync(x => x.ParentId == id && x.DateClosed == null);

    public async Task<int> GetFirstUnusedPrimaryNumberAsync(int year, int departmentId)
    {
        var allCodesInYearStr = await context.Assignments
            .Where(x => x.Year == year && x.ParentId == null && x.PrimaryDepartmentId == departmentId)
            .Select(x => x.Code)
            .ToArrayAsync();

        var numbers = ConvertStringNumberToIntArray(allCodesInYearStr);
        var reserved = await GetReservedNumbersByDepartmentId(departmentId);
        var result = FindFirstFreeNumber(numbers, reserved);

        return Convert.ToInt32(result);
    }

    private static short[] ConvertStringNumberToIntArray(string[] allCodesInYearStr)
    {
        var codeShort = allCodesInYearStr
            .Select(x => x.Split(' ', StringSplitOptions.RemoveEmptyEntries)[^1])
            .Select(x => Convert.ToInt16(x))
            .ToArray();
        Array.Sort(codeShort);

        return codeShort;
    }

    public async Task UpdateRangeAsync(IEnumerable<Assignment> assignments)
    {
        await context.Assignments.AddRangeAsync(assignments);
        await context.SaveChangesAsync();
    }

    public async Task AddRangeAsync(IEnumerable<Assignment> assignments)
    {
        context.Assignments.UpdateRange(assignments);
        await context.SaveChangesAsync();
    }

    public async Task<IEnumerable<Assignment>> SearchPrimaryByCode(string searchString, int amount)
    {
        return await context.Assignments
            .AsNoTracking()
            .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department)
            .Where(x => x.Code.Trim().Contains(searchString.Trim()) && x.ParentId == null)
            .ToListAsync();
    }

    public async Task<Assignment?> GetActivePrimaryByCodeAndYearAsync(string code, int year, CancellationToken ct = default)
        => await context.Assignments
            .AsTracking()
            .SingleOrDefaultAsync(x => x.ParentId == null && x.Year == year && x.Code == code, ct);

    public async Task AddWithoutSaveAsync(Assignment sender) => await context.Assignments.AddAsync(sender);

    public async Task<List<int>> GetAllIdsAsync()
        => await context.Assignments.Select(a => a.Id).ToListAsync();

    public async Task<int[]> GetSharedIds(int departmentId)
    {
        var results = await context.Assignments
            .Where(x => x.AssignmentDepartments.Any(department => department.DepartmentId == departmentId) && x.AssignmentDepartments.Count() > 1)
            .Select(x => x.Id)
            .ToArrayAsync();

        return results;
    }

    public async Task<int[]> GetAllIdsAsync(CancellationToken ct = default)
        => await context.Assignments.Select(x => x.Id).ToArrayAsync(ct);

    public async Task<Assignment?> GetLastRootDirectDescendantAsync()
    {
        var lastDirectDescendant = await context.Assignments
            .IgnoreQueryFilters()
            .Where(x => x.HierarchyPath.GetAncestor(1) == HierarchyId.GetRoot())
            .OrderBy(x => x.HierarchyPath)
            .LastOrDefaultAsync();

        return lastDirectDescendant;
    }

    public async Task<Assignment?> GetLastChildByIdAsync(int parentId)
    {
        var parent = await GetByIdAsync(parentId);
        var lastDirectDescendant = await context.Assignments
            .IgnoreQueryFilters()
            .Where(x => x.HierarchyPath.GetAncestor(1) == parent.HierarchyPath)
            .OrderBy(x => x.HierarchyPath)
            .LastOrDefaultAsync();

        return lastDirectDescendant;
    }

    private short FindFirstFreeNumber(short[] numbers, short[] reserved)
    {
        for (short i = 1; i < 1000; i++)
        {
            if (!numbers.Contains(i) && !reserved.Contains(Convert.ToInt16(i)))
            {
                return i;
            }
        }
        throw new Exception($"None of numbers 1 - 999 is free");
    }

    private async Task<short[]> GetReservedNumbersByDepartmentId(int departmentId)
    {
        return await context.ReservedNumbers.Where(x => x.DepartmentId == departmentId).Select(x => x.Number).ToArrayAsync();
    }

    public async Task<Assignment?> GetSuperiorAsync(HierarchyId hierarchyPath)
    {
        var result = await context.Assignments.SingleOrDefaultAsync(x => x.HierarchyPath == hierarchyPath.GetAncestor(1));

        return result;
    }

    public async Task<bool> PrimaryExistsByNumber(short number, int departmentId, int year)
    {
        var codes = await context.Assignments
            .Where(x => x.ParentId == null && x.Year == year && x.PrimaryDepartmentId == departmentId)
            .Select(x => x.Code)
            .ToArrayAsync();

        return ConvertStringNumberToIntArray(codes).Contains(number);
    }

    public async Task<List<PinnedAssignmentProjection>> GetPinnedAssignmentsAsync(Guid guid)
    {
        var pinned = context.People
            .Include(p => p.PinnedAssignments)
            .Where(p => p.GUID == guid)
            .Select(p => p.PinnedAssignments)
            .AsQueryable();

        var pinnedAnon = pinned
            .SelectMany(a => a.Select(x => new PinnedAssignmentProjection { Id = x.Id, Name = x.Name })).AsQueryable();

        return await pinnedAnon.ToListAsync();
    }

    public async Task<bool> IsPinnedByAsync(string userId, int assignmentId)
    {
        return await context.People
            .Include(p => p.PinnedAssignments)
            .Where(p => p.GUID == new Guid(userId))
            .AnyAsync(p => p.PinnedAssignments.Select(x => x.Id).Contains(assignmentId));
    }

    public async Task<Assignment> GetDetailByIdAsync(int id)
    {
        var query = context.Assignments
                .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
                .Include(x => x.AssignmentDepartments).ThenInclude(x => x.Department).ThenInclude(x => x.Admins)
                .Include(x => x.Category)
                .Include(x => x.Sections)
                .Include(x => x.Tags)
                .AsQueryable();

        var result = await query.SingleAsync(x => x.Id == id);

        return result;
    }

    public async Task<ReviewApprovers?> GetReviewApproversAsync(int id)
    {
        return await context.Assignments
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new ReviewApprovers(x.ResponsibleGuid))
            .SingleOrDefaultAsync();
    }

    public async Task<AssignmentHierarchyNode?> GetAssignmentHierarchyById(int id)
    {
        var primary = await GetAssignmentsPrimaryAssignmentAsync(id);

        return await context.Assignments
            .Where(x => x.Id == id)
            .Select(a => new AssignmentHierarchyNode
            {
                Id = a.Id,
                RootId = primary.Id,
                ResponsibleGuid = a.ResponsibleGuid,
                ParentId = a.ParentId,
                Level = a.Level,
                Code = a.Code,
                Name = a.Name,
                PercentFinished = a.PercentFinished,
                State = a.State,
                HasChildren = a.Subordinates.Any(),
                ParentState = a.Parent == null ? null : a.Parent.State,
                AssignmentPeople = a.AssignmentPeople.ToList()
            })
            .FirstOrDefaultAsync();
    }

    public async Task<List<AssignmentHierarchyNode>> GetHierarchyChildrenAsync(int id)
        => await context.Assignments
            .Where(x => x.ParentId == id)
            .Select(a => new AssignmentHierarchyNode
            {
                Id = a.Id,
                ResponsibleGuid = a.ResponsibleGuid,
                ParentId = a.ParentId,
                Level = a.Level,
                Code = a.Code,
                Name = a.Name,
                PercentFinished = a.PercentFinished,
                State = a.State,
                HasChildren = a.Subordinates.Any(),
                AssignmentPeople = a.AssignmentPeople.ToList()
            })
            .ToListAsync();

    public async Task<List<int>> GetDirectChildPercentsAsync(int id)
        => await context.Assignments
            .Where(x => x.ParentId == id)
            .Select(x => x.PercentFinished)
            .ToListAsync();

    public async Task<List<Assignment>> FindAllAncestorsTrackedAsync(HierarchyId nodeId)
       => await context.Assignments
        .AsTracking()
        .Where(ancestor => nodeId.IsDescendantOf(ancestor.HierarchyPath) && ancestor.HierarchyPath != nodeId)
       .OrderByDescending(ancestor => ancestor.HierarchyPath.GetLevel())
       .ToListAsync();

    public async IAsyncEnumerable<Assignment> GetDueAssignmentsAsync(List<int> daysBefore)
    {
        await foreach (var item in context.Assignments.AsNoTracking()
            .Include(x => x.AssignmentPeople).ThenInclude(x => x.Person)
            .Include(x => x.CreatedBy)
            .Where(a => StateExtensions.DueDateNotifyable.Contains(a.State))
            .Where(a => daysBefore.Contains(EF.Functions.DateDiffDay(DateTime.Today, a.DateOfExpectedCompletion)))
            .AsAsyncEnumerable())
        {
            yield return item;
        }
    }

    public async Task<bool> IsResponsiblePersonOrDeputyOfPrimaryAssignment(Guid userId, int assId)
    {
        var currentAssignment = await context.Assignments.FirstOrDefaultAsync(a => a.Id == assId);
        if (currentAssignment == null)
        {
            return false;
        }
        var primaryAssignment = await context.Assignments
            .Include(o => o.AssignmentPeople)
            .ThenInclude(ap => ap.Person)
            .SingleOrDefaultAsync(a => a.HierarchyPath == currentAssignment.HierarchyPath
            .GetAncestor(currentAssignment.HierarchyPath
            .GetLevel() - 1));
        if (primaryAssignment == null)
        {
            return false;
        }
        var solvers = primaryAssignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Solver);

        return solvers.Any(s => s.PersonGuid == userId || s.Person.DeputyGuid == userId);
    }

    public async Task<bool> HasDirectParticipationInRootTreeAsync(int assId, Guid userGuid)
    {
        var currentAssignment = await context.Assignments
            .Where(a => a.Id == assId)
            .Select(a => new { a.HierarchyPath })
            .FirstOrDefaultAsync();

        if (currentAssignment == null)
            return false;

        var rootPath = await context.Assignments
            .Where(a => a.HierarchyPath.GetAncestor(1) == HierarchyId.GetRoot()
                        && currentAssignment.HierarchyPath.IsDescendantOf(a.HierarchyPath))
            .Select(a => a.HierarchyPath)
            .SingleOrDefaultAsync();

        if (rootPath == null)
            return false;

        return await context.Assignments
            .Where(a => a.HierarchyPath.IsDescendantOf(rootPath))
            .AnyAsync(a => a.CreatedByGuid == userGuid
                        || a.AssignmentPeople.Any(ap => ap.PersonGuid == userGuid));
    }

    public async Task<string?> GetAssignmentCodeById(int id)
    {
        var assignment = await context.Assignments.SingleAsync(x => x.Id == id);

        return assignment.Code;
    }

    public async Task<Guid> GetAssignmentStorageKeyAsync(int assignmentId, CancellationToken ct)
    {
        var publicId = await context.Assignments
            .Where(a => a.Id == assignmentId)
            .Select(a => a.PublicId)
            .FirstOrDefaultAsync(ct);

        if (publicId == Guid.Empty)
            throw new AssignmentStorageIntegrityException(assignmentId);

        return publicId;
    }

    public async Task<int?> GetDepartmentIdAsync(int assignmentId)
        => await context.Assignments
            .Where(a => a.Id == assignmentId)

            .Select(a => (int?)a.PrimaryDepartmentId)
            .FirstOrDefaultAsync();

    public void SetOriginalRowVersion(Assignment assignment, byte[] rowVersion)
    {
        context.Entry(assignment).Property(x => x.RowVersion).OriginalValue = rowVersion;
    }
}
