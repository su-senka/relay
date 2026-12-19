using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Caching.Memory;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Core.Features.Teams;

// "Teams": read by whoever ITeamAccess lets see them.

/// <summary>The department's teams the caller may see: all of them, or for an outsider the ones they are in.</summary>
public record ListDepartmentTeamsQuery(int DepartmentId) : IRequest<List<TeamSummaryResponse>>;

/// <summary>The team page, with each member's open work in the team's department and <paramref name="Year"/>.</summary>
public record GetTeamQuery(int Id, int Year) : IRequest<TeamResponse>;

/// <summary>The teams a person is in that the caller may see (the person page).</summary>
public record ListTeamsQuery(Guid PersonGuid) : IRequest<List<TeamSummaryResponse>>;

public sealed class TeamQueryHandler(
    ITeamRepository teams,
    ITeamAccess access,
    IAssignmentVisibilityResolver visibility,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IMemoryCache cache)
    : IRequestHandler<ListDepartmentTeamsQuery, List<TeamSummaryResponse>>,
      IRequestHandler<GetTeamQuery, TeamResponse>,
      IRequestHandler<ListTeamsQuery, List<TeamSummaryResponse>>
{
    public async Task<List<TeamSummaryResponse>> Handle(ListDepartmentTeamsQuery request, CancellationToken cancellationToken)
    {
        var all = await access.SeesDepartmentTeamsAsync(request.DepartmentId, cancellationToken);
        var found = await teams.ListByDepartmentAsync(request.DepartmentId, all ? null : access.CallerGuid, cancellationToken);
        return found.Select(TeamSummaryResponse.From).ToList();
    }

    public async Task<TeamResponse> Handle(GetTeamQuery request, CancellationToken cancellationToken)
    {
        var team = await access.GetReadableAsync(request.Id, cancellationToken);
        var members = await teams.GetMemberGuidsAsync(team.Id, cancellationToken);
        var context = await visibility.ForDepartmentAsync(team.DepartmentId, cancellationToken);
        var work = (await teams.CountOpenWorkAsync(members, team.DepartmentId, request.Year, context, cancellationToken))
            .ToDictionary(w => w.PersonGuid);
        var names = await DirectoryNames.ResolveAsync(members, directory, personsMapper, cache);

        return new TeamResponse
        {
            Id = team.Id,
            DepartmentId = team.DepartmentId,
            DepartmentCode = team.DepartmentCode,
            DepartmentAbbreviation = team.DepartmentAbbreviation,
            Name = team.Name,
            Description = team.Description,
            MemberCount = team.MemberCount,
            CanManage = await access.CanManageAsync(team.DepartmentId, cancellationToken),
            Members = members
                .Select(m => new TeamMemberResponse
                {
                    Person = names[m],
                    Open = work.GetValueOrDefault(m)?.Open ?? 0,
                    Overdue = work.GetValueOrDefault(m)?.Overdue ?? 0,
                })
                .OrderBy(m => m.Person.DisplayName, StringComparer.InvariantCultureIgnoreCase)
                .ToList(),
        };
    }

    public async Task<List<TeamSummaryResponse>> Handle(ListTeamsQuery request, CancellationToken cancellationToken)
    {
        var result = new List<TeamSummaryResponse>();
        foreach (var team in await teams.ListOfPersonAsync(request.PersonGuid, cancellationToken))
        {
            if (request.PersonGuid == access.CallerGuid
                || await access.SeesDepartmentTeamsAsync(team.DepartmentId, cancellationToken)
                || await teams.IsMemberAsync(team.Id, access.CallerGuid, cancellationToken))
                result.Add(TeamSummaryResponse.From(team));
        }

        return result;
    }
}
