using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Sections.Models;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class SectionsRepository(RelayContext context) : ISectionsRepository
{
    public async Task<IEnumerable<Section>> GetSectionsBySearchStringAsync(string searchString, int departmentId, int autoCompleteMax, CancellationToken cancellationToken)
    {
        if (autoCompleteMax == 0)
            autoCompleteMax = 5;

        if (searchString == "_")
        {
            return await context.Sections.Where(x => x.DepartmentId == departmentId).OrderBy(x => x.Name).Take(autoCompleteMax).ToListAsync(cancellationToken);
        }

        return await context.Sections.Where(x => x.Name.Contains(searchString.Trim().ToLower()) && x.DepartmentId == departmentId).OrderBy(x => x.Name).Take(autoCompleteMax).ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Section sender)
    {
        await context.Sections.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    public async Task<Section> GetByIdAsync(int id)
    {
        var section = await context.Sections.AsTracking().SingleAsync(x => x.Id == id);
        return section ?? throw new ArgumentNullException(nameof(id))
        {
            HelpLink = null,
            HResult = 0,
            Source = null
        };
    }

    public async Task UpdateAsync(Section sender)
    {
        context.Sections.Update(sender);
        await context.SaveChangesAsync();
    }

    public async Task<IEnumerable<Section>> GetDepartmentsSectionsAsync(int departmentId)
    {
        var sections = await context.Sections.Where(x => x.DepartmentId == departmentId).Select(x => new Section
        {
            Id = x.Id,
            Name = x.Name,
            TotalAssignments = x.Assignments.Count(),
            TotalCompletedAssignments = x.Assignments.Count(assignment => assignment.State == State.Completed)
        })
            .ToListAsync();

        return sections;
    }

    public async Task<bool> Async(string name, int departmentId)
    {
        var exists = await context.Sections.AnyAsync(x => x.DepartmentId == departmentId && x.Name.Trim().ToLower() == name.Trim().ToLower());

        return exists;
    }

    public async Task<int> CountDepartmentsAsync(int departmentId) => await context.Sections.Where(x => x.DepartmentId == departmentId).CountAsync();

    public async Task<IEnumerable<Section>> GetSectionStatisticsAsync(GetSectionStatisticsFilter filter)
    {
        var query = context.Sections.Where(x => x.DepartmentId == filter.DepartmentId);

        var returnAll = filter.ReturnAllSections;
        var filterBySections = filter.SectionIds.Count != 0;

        switch ((returnAll, filterBySections))
        {
            case (true, _):
                break;

            case (false, true):
                query = query.Where(x => filter.SectionIds.Contains(x.Id));
                break;

            case (false, false):
                query = query.Take(4);
                break;
        }

        query = query.Select(x => new Section
        {
            Id = x.Id,
            Name = x.Name,
            TotalAssignments = x.Assignments.Count(assignment => assignment.Year == filter.Year),
            TotalCompletedAssignments = x.Assignments.Count(assignment => assignment.Year == filter.Year && assignment.State == State.Completed),
            TotalLateAssignments = x.Assignments.Count(assignment => assignment.Year == filter.Year && assignment.DateOfExpectedCompletion < DateTime.Today && assignment.State == State.Ongoing),
        });

        return await query.ToArrayAsync();
    }

    public async Task DeleteAsync(Section section)
    {
        context.Remove(section);
        await context.SaveChangesAsync();
    }

    public async Task<bool> AnyAssignmentsAsync(int id)
    {
        return await context.Assignments.Include(a => a.Sections).AnyAsync(a => a.Sections.Any(c => c.Id == id));
    }
}
