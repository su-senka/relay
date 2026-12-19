using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Caching.Memory;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Auditing.Contracts.Queries.GetAssignmentHistory;
using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;

public class GetAssignmentHistoryHandler(
    IAssignmentVisibilityResolver visibility,
    IUnitOfWork unitOfWork,
    IAssignmentHistoryService historyService,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IMemoryCache cache)
    : IRequestHandler<GetAssignmentHistoryQuery, GetAssignmentHistoryResponse>
{
    private static readonly AssignmentChangeKind[] AttachmentKinds =
        [AssignmentChangeKind.AttachmentAdded, AssignmentChangeKind.AttachmentRemoved, AssignmentChangeKind.AttachmentRestored];

    public async Task<GetAssignmentHistoryResponse> Handle(
        GetAssignmentHistoryQuery request, CancellationToken cancellationToken)
    {
        // Same guard as the detail: a 404 for an assignment that is gone or hidden (a lock), so its
        // history - names, dates, who did what - is no way around the lock by guessing the id.
        await visibility.EnsureVisibleAsync(request.AssignmentId, cancellationToken);

        DateTime? since = request.All ? null : DateTime.UtcNow.AddDays(-request.MaxDaysOld);
        int? maxCorrelations = request.All ? null : request.Take + 1;

        var entries = await historyService.GetChangeLogAsync(
            request.AssignmentId, since, maxCorrelations,
            request.IncludeAttachments ? null : AttachmentKinds, cancellationToken);

        var groups = entries
            .GroupBy(e => e.CorrelationId)
            .ToList();

        var hasMore = !request.All && groups.Count > request.Take;
        if (hasMore)
            groups.RemoveAt(groups.Count - 1);

        var names = await ResolveDirectoryNamesAsync(groups.SelectMany(g => g));
        var hidden = await HiddenRelatedAsync(request.AssignmentId, groups.SelectMany(g => g), cancellationToken);
        var hiddenLinks = await HiddenLinksAsync(groups.SelectMany(g => g), cancellationToken);

        var result = groups.Select(g =>
        {
            var items = g.ToList();
            var first = items[0];

            return new HistoryEntryResponse
            {
                CorrelationId = g.Key,

                OccurredAtUtc = DateTime.SpecifyKind(first.OccurredAtUtc, DateTimeKind.Utc),
                Actor = names[first.ActorGuid],
                IsSystemGenerated = items.All(IsSystem),
                Note = items.Select(i => i.Note).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                Items = items.Select(i => new HistoryItemResponse
                {
                    Kind = i.Kind.ToString(),
                    IsSystemGenerated = IsSystem(i),
                    Fields = i.Fields.Select(f => RedactLink(Redact(MapField(f, names), hidden), hiddenLinks)).ToList(),
                }).ToList(),
            };
        }).ToList();

        return new GetAssignmentHistoryResponse { Entries = result, HasMore = hasMore };
    }

    /// <summary>
    /// A sub-task or an ancestor the caller may not open is not named: the line
    /// stays - the event happened - but its code and name do not, nor is there a link to a 404.
    /// </summary>
    private async Task<(IReadOnlySet<string> Children, IReadOnlySet<string> Ancestors)> HiddenRelatedAsync(
        int assignmentId, IEnumerable<AssignmentChangeLogEntry> entries, CancellationToken ct)
    {
        var fields = entries.SelectMany(e => e.Fields).ToList();
        var children = CodesOf(fields, AuditFieldKeys.SubAssignment);
        var ancestors = CodesOf(fields, AuditFieldKeys.Ancestor);
        if (children.Count == 0 && ancestors.Count == 0)
            return (new HashSet<string>(), new HashSet<string>());

        var context = await visibility.ForAssignmentAsync(assignmentId, ct);
        return await unitOfWork.AssignmentRepository.HiddenRelatedCodesAsync(assignmentId, children, ancestors, context);

        static List<string> CodesOf(List<AuditFieldChange> fields, string key) =>
            fields.Where(f => f.Field == key)
                .SelectMany(f => new[] { f.From, f.To })
                .OfType<string>()
                .Distinct()
                .ToList();
    }

    /// <summary>
    /// A linked task the caller may not open, or one deleted since: the
    /// line says a link came or went, not to what.
    /// </summary>
    private async Task<IReadOnlySet<int>> HiddenLinksAsync(IEnumerable<AssignmentChangeLogEntry> entries, CancellationToken ct)
    {
        var ids = LinkIds(entries);
        if (ids.Count == 0)
            return new HashSet<int>();

        var context = await visibility.ForCallerAsync(ct);
        return await unitOfWork.AssignmentRepository.HiddenAmongAsync(ids, context, ct);
    }

    /// <summary>The ids in the "Related to" lines of these entries.</summary>
    public static List<int> LinkIds(IEnumerable<AssignmentChangeLogEntry> entries) =>
        entries.SelectMany(e => e.Fields)
            .Where(f => f.Field == AuditFieldKeys.Link)
            .SelectMany(f => new[] { f.From, f.To })
            .Select(v => int.TryParse(v, out var id) ? id : (int?)null)
            .OfType<int>()
            .Distinct()
            .ToList();

    public const string HiddenLink = "a related task you can't access";

    private static HistoryFieldChangeResponse RedactLink(HistoryFieldChangeResponse f, IReadOnlySet<int> hidden)
    {
        if (f.Field != AuditFieldKeys.Link)
            return f;

        bool Hide(string? id) => id is null || !int.TryParse(id, out var n) || hidden.Contains(n);
        var hideFrom = f.From is not null && Hide(f.From);
        var hideTo = f.To is not null && Hide(f.To);
        return new HistoryFieldChangeResponse
        {
            Field = f.Field,
            From = hideFrom ? null : f.From,
            FromLabel = hideFrom ? HiddenLink : f.FromLabel,
            To = hideTo ? null : f.To,
            ToLabel = hideTo ? HiddenLink : f.ToLabel,
        };
    }

    public const string HiddenSubAssignment = "hidden sub-task";
    public const string HiddenAncestor = "hidden task";

    private static HistoryFieldChangeResponse Redact(
        HistoryFieldChangeResponse f, (IReadOnlySet<string> Children, IReadOnlySet<string> Ancestors) hidden)
    {
        var (set, label) = f.Field switch
        {
            AuditFieldKeys.SubAssignment => (hidden.Children, HiddenSubAssignment),
            AuditFieldKeys.Ancestor => (hidden.Ancestors, HiddenAncestor),
            _ => (null, null),
        };
        if (set is null || set.Count == 0)
            return f;

        var hideFrom = f.From is { } from && set.Contains(from);
        var hideTo = f.To is { } to && set.Contains(to);
        return new HistoryFieldChangeResponse
        {
            Field = f.Field,
            From = hideFrom ? null : f.From,
            FromLabel = hideFrom ? label : f.FromLabel,
            To = hideTo ? null : f.To,
            ToLabel = hideTo ? label : f.ToLabel,
        };
    }

    // Sub-task rows written before item 8d say system; a person made them, as the new ones say.
    private static bool IsSystem(AssignmentChangeLogEntry e) =>
        e.IsSystemGenerated && e.Kind is not (AssignmentChangeKind.SubAssignmentCreated or AssignmentChangeKind.SubAssignmentDeleted);

    private static HistoryFieldChangeResponse MapField(
        AuditFieldChange f, IReadOnlyDictionary<Guid, PersonResponse> names)
    {
        return new HistoryFieldChangeResponse
        {
            Field = NormalizeFieldKey(f.Field),
            From = f.From,
            To = f.To,
            FromLabel = f.FromLabel ?? ResolvePersonLabel(f.From, names),
            ToLabel = f.ToLabel ?? ResolvePersonLabel(f.To, names),
        };
    }

    private static string NormalizeFieldKey(string field) => field switch
    {
        "ManagerOwnerId" => AuditFieldKeys.Owner,
        "ResponsibleGuid" => AuditFieldKeys.Responsible,
        "Coworkers" => AuditFieldKeys.ForRelationship(Relationship.Coworker),
        "Sections" => AuditFieldKeys.Section,
        _ => field,
    };

    private static string? ResolvePersonLabel(
        string? rawValue, IReadOnlyDictionary<Guid, PersonResponse> names)
    {
        return rawValue is not null
               && Guid.TryParse(rawValue, out var guid)
               && names.TryGetValue(guid, out var person)
            ? person.DisplayName
            : null;
    }

    private Task<Dictionary<Guid, PersonResponse>> ResolveDirectoryNamesAsync(
        IEnumerable<AssignmentChangeLogEntry> entries)
    {
        var guids = new HashSet<Guid>();

        foreach (var entry in entries)
        {
            guids.Add(entry.ActorGuid);

            foreach (var field in entry.Fields)
            {
                if (field.FromLabel is null && Guid.TryParse(field.From, out var from))
                    guids.Add(from);
                if (field.ToLabel is null && Guid.TryParse(field.To, out var to))
                    guids.Add(to);
            }
        }

        return DirectoryNames.ResolveAsync(guids, directory, personsMapper, cache);
    }
}
