using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Attachments.Models;
using Relay.Infra.Extensions;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

public class AttachmentsRepository(RelayContext context) : IAttachmentsRepository
{
    public async Task<Attachment> GetByIdAsync(int id)
    {
        var attachment = await context.Attachments.FindAsync(id) ??
            throw new Exception($"Attachment with ID: {id} does not exist.");

        return attachment;
    }

    public async Task<IEnumerable<Attachment>> GetAttachmentsByAssignmentAsync(int id)
    {
        var attachments = await context.Attachments
            .Where(x => x.AssignmentId == id && x.IsHidden == false)
            .OrderByDescending(x => x.DateInserted)
            .ToListAsync();

        return attachments;
    }

    public async Task<(IEnumerable<Attachment> Items, int Total)> GetPaginatedAssignments(AttachmentGridFilters filters)
    {
        var query = BuildQuery(filters);
        var total = await query.CountAsync();

        var items = await query
            .OrderBy(x => x.DateInserted)
            .Skip(filters.Skip)
            .Take(filters.Take)
            .ToListAsync();

        return (items, total);
    }

    private IQueryable<Attachment> BuildQuery(AttachmentGridFilters filters)
    {
        int? sectionId = filters.Section?.Id;

        var query = context.Attachments
            .Include(x => x.Assignment)
                .ThenInclude(x => x.AssignmentDepartments)
                    .ThenInclude(x => x.Department)
            .Where(x =>
                x.Assignment.AssignmentDepartments.Any(u => u.DepartmentId == filters.DepartmentId) &&
                x.Assignment.Year == filters.Year)
            .AsQueryable();

        query = ApplyFilters(
            sectionId,
            filters.AssignmentName,
            filters.AssignmentCode,
            filters.Name,
            filters.AddedBy,
            filters.DateAddedFrom,
            filters.DateAddedTo,
            filters.DateAssignmentAddedFrom,
            filters.DateAssignmentAddedTo,
            query);

        return query;
    }

    private static IQueryable<Attachment> ApplyFilters(int? sectionId, string? assName, string? assCode, string? name, Guid? addedBy, DateTime? dateAddedFrom, DateTime? dateAddedTo, DateTime? dateAssignmentAddedFrom, DateTime? dateAssignmentAddedTo, IQueryable<Attachment> query)
    {
        query = FilterBySection(sectionId, query);
        query = FilterByAssName(assName, query);
        query = FilterByAssCode(assCode, query);
        query = FilterByName(name, query);
        query = FilterByAddedBy(addedBy, query);
        query = FilterByAddedDateRange(dateAddedFrom, dateAddedTo, query);
        query = FilterByAssignmentAddedDateRange(dateAssignmentAddedFrom, dateAssignmentAddedTo, query);

        return query;
    }

    private static IQueryable<Attachment> FilterBySection(int? sectionId, IQueryable<Attachment> query)
    {
        if (sectionId == null)
            return query;

        query = query.Where(x => x.Assignment.Sections.Any(section => section.Id == sectionId));

        return query;
    }

    private static IQueryable<Attachment> FilterByAssCode(string? assCode, IQueryable<Attachment> query)
    {
        if (string.IsNullOrEmpty(assCode))
            return query;

        var assignmentCode = assCode.PrepareForComparison();
        query = query.Where(x => x.Assignment.Code.ToString().Contains(assignmentCode));

        return query;
    }

    private static IQueryable<Attachment> FilterByAssName(string? assName, IQueryable<Attachment> query)
    {
        if (string.IsNullOrEmpty(assName))
            return query;

        query = query.Where(x => x.Assignment.Name.Trim().Contains(assName.Trim(), StringComparison.CurrentCultureIgnoreCase));

        return query;
    }

    private static IQueryable<Attachment> FilterByAssignmentAddedDateRange(DateTime? dateAssignmentAddedFrom, DateTime? dateAssignmentAddedTo, IQueryable<Attachment> query)
    {
        DateTime from = DateTime.MinValue;
        DateTime to = DateTime.MaxValue;

        if (dateAssignmentAddedFrom != null)
            from = (DateTime)dateAssignmentAddedFrom;
        if (dateAssignmentAddedTo != null)
            to = (DateTime)dateAssignmentAddedTo;

        query = query.Where(x => x.Assignment.DateCreated.Date >= from.Date && x.Assignment.DateCreated.Date <= to.Date);

        return query;
    }

    private static IQueryable<Attachment> FilterByAddedDateRange(DateTime? dateAddedFrom, DateTime? dateAddedTo, IQueryable<Attachment> query)
    {
        DateTime from = DateTime.MinValue;
        DateTime to = DateTime.MaxValue;

        if (dateAddedFrom != null)
            from = (DateTime)dateAddedFrom;
        if (dateAddedTo != null)
            to = (DateTime)dateAddedTo;

        query = query.Where(x => x.DateInserted.Date >= from.Date && x.DateInserted.Date <= to.Date);

        return query;
    }

    private static IQueryable<Attachment> FilterByAddedBy(Guid? addedBy, IQueryable<Attachment> query)
    {
        if (addedBy == null)
            return query;

        query = query.Where(x => x.AuthorGuid == addedBy);
        return query;
    }

    private static IQueryable<Attachment> FilterByName(string? name, IQueryable<Attachment> query)
    {
        if (string.IsNullOrEmpty(name))
            return query;

        query = query.Where(x => x.Name.Trim().Contains(name.Trim(), StringComparison.CurrentCultureIgnoreCase));

        return query;
    }

    public async Task AddAsync(Attachment sender)
    {
        await context.Attachments.AddAsync(sender);
        await context.SaveChangesAsync();
    }

    public async Task UpdateAsync(Attachment sender)
    {
        context.Attachments.Update(sender);
        await context.SaveChangesAsync();
    }

    public Task<bool> ExistsActiveByNameAsync(int assignmentId, string name, CancellationToken ct = default)
    {
        return context.Attachments
            .Where(a => a.AssignmentId == assignmentId && !a.IsHidden && a.Name == name)
            .AnyAsync(ct);
    }

    public Task<Attachment?> GetByAssignmentAndNameAsync(int assignmentId, string name, CancellationToken ct = default)
    {
        return context.Attachments
            .Where(a => a.AssignmentId == assignmentId && a.Name == name)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<(string FilePath, bool IsHidden)>> GetStorageIndexAsync(CancellationToken ct = default)
    {
        var rows = await context.Attachments
            .Select(a => new { a.FilePath, a.IsHidden })
            .ToListAsync(ct);

        return rows.Select(r => (r.FilePath, r.IsHidden)).ToList();
    }
}
