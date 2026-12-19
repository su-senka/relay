using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Caching.Memory;
using Relay.Core.Contracts.People;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Auditing.Contracts.Queries.GetAssignmentHistory;
using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;

public class GetAssignmentHistoryHandler(
    IAssignmentHistoryService historyService,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IMemoryCache cache)
    : IRequestHandler<GetAssignmentHistoryQuery, GetAssignmentHistoryResponse>
{
    public async Task<GetAssignmentHistoryResponse> Handle(
        GetAssignmentHistoryQuery request, CancellationToken cancellationToken)
    {
        var since = DateTime.UtcNow.AddDays(-request.MaxDaysOld);

        var entries = await historyService.GetChangeLogAsync(
            request.AssignmentId, since, request.Take + 1, cancellationToken);

        var groups = entries
            .GroupBy(e => e.CorrelationId)
            .ToList();

        var hasMore = groups.Count > request.Take;
        if (hasMore)
            groups.RemoveAt(groups.Count - 1);

        var names = await ResolveDirectoryNamesAsync(groups.SelectMany(g => g));

        var result = groups.Select(g =>
        {
            var items = g.ToList();
            var first = items[0];

            return new HistoryEntryResponse
            {
                CorrelationId = g.Key,

                OccurredAtUtc = DateTime.SpecifyKind(first.OccurredAtUtc, DateTimeKind.Utc),
                Actor = names[first.ActorGuid],
                IsSystemGenerated = items.All(i => i.IsSystemGenerated),
                Note = items.Select(i => i.Note).FirstOrDefault(n => !string.IsNullOrWhiteSpace(n)),
                Items = items.Select(i => new HistoryItemResponse
                {
                    Kind = i.Kind.ToString(),
                    IsSystemGenerated = i.IsSystemGenerated,
                    Fields = i.Fields.Select(f => MapField(f, names)).ToList(),
                }).ToList(),
            };
        }).ToList();

        return new GetAssignmentHistoryResponse { Entries = result, HasMore = hasMore };
    }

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

    private async Task<Dictionary<Guid, PersonResponse>> ResolveDirectoryNamesAsync(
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

        var resolved = new Dictionary<Guid, PersonResponse>(guids.Count);

        foreach (var guid in guids)
        {
            resolved[guid] = (await cache.GetOrCreateAsync($"history-actor:{guid}", async cacheEntry =>
            {
                var directoryPerson = await directory.GetPersonAsync(guid);

                var isPlaceholder = directoryPerson.Email == "Not Found";
                cacheEntry.AbsoluteExpirationRelativeToNow =
                    isPlaceholder ? TimeSpan.FromMinutes(1) : TimeSpan.FromMinutes(15);

                if (isPlaceholder)
                {
                    return new PersonResponse
                    {
                        Guid = guid.ToString(),
                        DisplayName = $"Unknown user ({guid.ToString()[..8]})",
                    };
                }

                var dto = personsMapper.ToPersonDto(directoryPerson);
                return new PersonResponse
                {
                    Guid = dto.Guid,
                    DisplayName = dto.DisplayName,
                    Username = dto.Username,
                    Email = dto.Email,
                };
            }))!;
        }

        return resolved;
    }
}
