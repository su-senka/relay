using System.Globalization;
using System.Security.Claims;
using System.Text;
using Relay.Core.Common.Messaging;
using Relay.Core.Common;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Core.Features.Assignments.Queries.MentionCandidates;

/// <summary>A person the `@` menu offers.</summary>
public sealed class MentionCandidateResponse
{
    public string Guid { get; init; } = string.Empty;
    public string DisplayName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;

    /// <summary>On the assignment: Responsible, Solver, Coworker or Informed. Anyone else is added as Informed when mentioned.</summary>
    public bool IsParticipant { get; init; }
}

/// <summary>
/// The `@` menu for assignment <paramref name="Id"/>: its people first, by role (Solver, Responsible,
/// Coworker, Informed) then by name, then the directory; never the caller. An empty
/// <paramref name="Term"/> gives the people on it only.
/// </summary>
public record MentionCandidatesQuery(int Id, string Term) : IRequest<List<MentionCandidateResponse>>
{
    public const int Take = 8;
}

public sealed class MentionCandidatesHandler(
    IUnitOfWork unitOfWork,
    IAssignmentVisibilityResolver visibility,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    ICurrentUserPrincipal currentUser) : IRequestHandler<MentionCandidatesQuery, List<MentionCandidateResponse>>
{
    public async Task<List<MentionCandidateResponse>> Handle(MentionCandidatesQuery request, CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);

        var assignment = await unitOfWork.AssignmentRepository.GetByIdAsync(request.Id);
        currentUser.Principal.TryGetGuid(out var caller);

        // A person in two roles counts once, at the first.
        var rank = new Dictionary<System.Guid, int>();
        void Rank(System.Guid g, int r)
        {
            if (g != System.Guid.Empty && g != caller && !rank.ContainsKey(g))
                rank[g] = r;
        }
        foreach (var p in assignment.AssignmentPeople.Where(p => p.Relationship == Relationship.Solver))
            Rank(p.PersonGuid, 0);
        Rank(assignment.ResponsibleGuid, 1);
        foreach (var p in assignment.AssignmentPeople.Where(p => p.Relationship == Relationship.Coworker))
            Rank(p.PersonGuid, 2);
        foreach (var p in assignment.AssignmentPeople.Where(p => p.Relationship == Relationship.Informed))
            Rank(p.PersonGuid, 3);

        var term = Fold(request.Term);
        var byName = StringComparer.InvariantCultureIgnoreCase;
        var participants = (await directory.GetPeopleAsync(rank.Keys.ToList()))
            .Where(u => !u.IsNotFound)
            .Select(personsMapper.ToPersonDto)
            .Where(p => System.Guid.TryParse(p.Guid, out _))
            .Where(p => term.Length == 0 || Fold(p.DisplayName).Contains(term, StringComparison.Ordinal))
            .OrderBy(p => rank[System.Guid.Parse(p.Guid)]).ThenBy(p => p.DisplayName, byName)
            .Select(p => (Person: p, IsParticipant: true))
            .ToList();

        var rows = participants;
        if (term.Length > 0 && rows.Count < MentionCandidatesQuery.Take)
        {
            var departmentCode = currentUser.Principal is { } principal && principal.TryGetDepartment(out var code) ? code : 0;
            var seen = rows.Select(r => r.Person.Guid).ToHashSet(StringComparer.OrdinalIgnoreCase);
            seen.Add(caller.ToString());
            var others = (await directory.SearchAsync(request.Term.Trim(), MentionCandidatesQuery.Take, departmentCode))
                .Where(u => !u.IsNotFound)
                .Select(personsMapper.ToPersonDto)
                .Where(p => seen.Add(p.Guid));
            rows = rows.Concat(others.Select(p => (Person: p, IsParticipant: false))).ToList();
        }

        return rows.Take(MentionCandidatesQuery.Take).Select(r => new MentionCandidateResponse
        {
            Guid = r.Person.Guid.ToLowerInvariant(),
            DisplayName = r.Person.DisplayName,
            Email = r.Person.Email,
            IsParticipant = r.IsParticipant,
        }).ToList();
    }

    /// <summary>Lower case without diacritics: "Müller" is found by "muller".</summary>
    private static string Fold(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC).ToLowerInvariant();
    }
}
