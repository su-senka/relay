using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.Teams;

// "Teams".

public sealed record CreateTeamRequest(int DepartmentId, string Name, string? Description, List<Guid>? MemberGuids);

/// <summary><see cref="MemberGuids"/>: the members it is to have; null leaves them as they are.</summary>
public sealed record UpdateTeamRequest(string Name, string? Description, List<Guid>? MemberGuids);

public class TeamSummaryResponse
{
    public int Id { get; init; }
    public int DepartmentId { get; init; }
    public int DepartmentCode { get; init; }
    public string DepartmentAbbreviation { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int MemberCount { get; init; }

    internal static TeamSummaryResponse From(TeamSummary g) => new()
    {
        Id = g.Id,
        DepartmentId = g.DepartmentId,
        DepartmentCode = g.DepartmentCode,
        DepartmentAbbreviation = g.DepartmentAbbreviation,
        Name = g.Name,
        Description = g.Description,
        MemberCount = g.MemberCount,
    };
}

/// <summary>The team page: its members, each with their open work in the team's department and the year asked.</summary>
public sealed class TeamResponse : TeamSummaryResponse
{
    /// <summary>The caller may rename it, change its members or delete it.</summary>
    public bool CanManage { get; init; }

    /// <summary>By name.</summary>
    public List<TeamMemberResponse> Members { get; init; } = [];
}

public sealed class TeamMemberResponse
{
    public required PersonResponse Person { get; init; }

    /// <summary>Ongoing as Solver or Coworker, in the team's department and the year asked.</summary>
    public int Open { get; init; }

    /// <summary>Of <see cref="Open"/>, those past their deadline.</summary>
    public int Overdue { get; init; }
}

public sealed record CreatedTeamResponse(int Id);
