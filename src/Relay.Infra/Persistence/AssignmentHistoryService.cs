using Microsoft.EntityFrameworkCore;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Auditing;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence;

public sealed class AssignmentHistoryService(RelayContext db) : IAssignmentHistoryService
{
    public async Task<IReadOnlyList<AssignmentChangeLogEntry>> GetChangeLogAsync(
        int assignmentId, DateTime? sinceUtc = null, int? maxCorrelations = null,
        IReadOnlyCollection<AssignmentChangeKind>? excludeKinds = null,
        CancellationToken cancellationToken = default)
    {
        var query = db.Set<AssignmentChangeLogEntry>()
            .AsNoTracking()
            .Where(e => e.AssignmentId == assignmentId);

        if (sinceUtc is not null)
            query = query.Where(e => e.OccurredAtUtc >= sinceUtc);

        if (excludeKinds is { Count: > 0 })
            query = query.Where(e => !excludeKinds.Contains(e.Kind));

        if (maxCorrelations is not null)
        {
            var topCorrelations = await query
                .GroupBy(e => e.CorrelationId)
                .OrderByDescending(g => g.Max(e => e.OccurredAtUtc))
                .ThenByDescending(g => g.Max(e => e.Id))
                .Select(g => g.Key)
                .Take(maxCorrelations.Value)
                .ToListAsync(cancellationToken);

            query = query.Where(e => topCorrelations.Contains(e.CorrelationId));
        }

        return await query
            .OrderByDescending(e => e.OccurredAtUtc)
            .ThenByDescending(e => e.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<AssignmentSnapshot?> ReconstructAsOfAsync(
        int assignmentId, DateTime asOfUtc, CancellationToken cancellationToken = default)
    {
        var assignment = await db.Set<Assignment>()
            .TemporalAsOf(asOfUtc)
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == assignmentId, cancellationToken);

        if (assignment is null)
            return null;

        var people = await db.Set<AssignmentPerson>()
            .TemporalAsOf(asOfUtc)
            .AsNoTracking()
            .Where(p => p.AssignmentId == assignmentId)
            .ToListAsync(cancellationToken);

        var modifiedBy = await db.Set<Assignment>()
            .TemporalAsOf(asOfUtc)
            .IgnoreQueryFilters()
            .Where(a => a.Id == assignmentId)
            .Select(a => EF.Property<Guid?>(a, nameof(IAuditable.LastModifiedByGuid)))
            .FirstOrDefaultAsync(cancellationToken);

        return new AssignmentSnapshot
        {
            AsOfUtc = asOfUtc,
            AssignmentId = assignment.Id,
            Name = assignment.Name,
            Description = assignment.Description,
            State = assignment.State,
            PercentFinished = assignment.PercentFinished,
            DateStarted = assignment.DateStarted,
            DateOfExpectedCompletion = assignment.DateOfExpectedCompletion,
            CategoryId = assignment.CategoryId,
            ResponsibleGuid = assignment.ResponsibleGuid,
            LastModifiedByGuid = modifiedBy,
            PeopleByRelationship = people
                .GroupBy(p => p.Relationship)
                .ToDictionary(g => g.Key, g => g.Select(p => p.PersonGuid).ToList()),
        };
    }
}
