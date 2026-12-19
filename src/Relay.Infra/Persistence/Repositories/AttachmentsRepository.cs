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
            throw new KeyNotFoundException($"Attachment {id} was not found.");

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

        var items = await Sorted(query, filters.Sort)
            .Skip(filters.Skip)
            .Take(filters.Take)
            .ToListAsync();

        return (items, total);
    }

    /// <summary>The rows of the admin list without paging (the Excel export asks for one more than its cap to detect overflow).</summary>
    public async Task<IReadOnlyList<Attachment>> GetForExportAsync(AttachmentGridFilters filters, int take, CancellationToken ct = default)
        => await Sorted(BuildQuery(filters), filters.Sort).Take(take).ToListAsync(ct);

    // Id breaks ties so paging is stable.
    private static IOrderedQueryable<Attachment> Sorted(IQueryable<Attachment> query, AttachmentSort sort) => sort switch
    {
        AttachmentSort.DateInsertedAsc => query.OrderBy(x => x.DateInserted).ThenBy(x => x.Id),
        AttachmentSort.NameAsc => query.OrderBy(x => x.Name).ThenBy(x => x.Id),
        AttachmentSort.SizeDesc => query.OrderByDescending(x => x.SizeBytes).ThenByDescending(x => x.Id),
        _ => query.OrderByDescending(x => x.DateInserted).ThenByDescending(x => x.Id),
    };

    private IQueryable<Attachment> BuildQuery(AttachmentGridFilters filters)
    {
        int? sectionId = filters.Section?.Id;

        // The Assignment global query filter (soft-deleted tasks) applies through the required navigation,
        // so a deleted task's attachments are not listed.
        var query = context.Attachments
            .AsNoTracking()
            .Include(x => x.Assignment)
                .ThenInclude(x => x.PrimaryDepartment)
            .Where(x => x.Assignment.Year == filters.Year);

        if (filters.DepartmentId is { } departmentId)
            query = query.Where(x => x.Assignment.AssignmentDepartments.Any(u => u.DepartmentId == departmentId));

        query = filters.State switch
        {
            AttachmentStateFilter.Active => query.Where(x => !x.IsHidden),
            AttachmentStateFilter.Deleted => query.Where(x => x.IsHidden),
            _ => query,
        };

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

        // Contains(.., IgnoreCase) does not translate; the database collation is case-insensitive.
        var needle = assName.Trim();
        query = query.Where(x => x.Assignment.Name.Contains(needle));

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

        var needle = name.Trim();
        query = query.Where(x => x.Name.Contains(needle));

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

    public async Task<IReadOnlyList<(int Id, string FilePath)>> GetRowsWithoutSizeAsync(int afterId, int take, CancellationToken ct = default)
    {
        var rows = await context.Attachments
            .Where(a => a.SizeBytes == null && a.Id > afterId)
            .OrderBy(a => a.Id)
            .Take(take)
            .Select(a => new { a.Id, a.FilePath })
            .ToListAsync(ct);

        return rows.Select(r => (r.Id, r.FilePath)).ToList();
    }

    // ExecuteUpdate: a backfill is no user edit, so it neither audits nor touches DateModified.
    public async Task SetSizesAsync(IReadOnlyDictionary<int, long> sizes, CancellationToken ct = default)
    {
        foreach (var (id, size) in sizes)
            await context.Attachments
                .Where(a => a.Id == id)
                .ExecuteUpdateAsync(s => s.SetProperty(a => a.SizeBytes, (long?)size), ct);
    }
}
