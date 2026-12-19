using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Domain;
using Relay.Core.Features.Teams;
using Relay.Infra.Persistence.Context;

namespace Relay.Infra.Persistence.Repositories;

/// <summary>"Teams".</summary>
public sealed class TeamRepository(RelayContext context) : ITeamRepository
{
    private static readonly Expression<Func<Team, TeamSummary>> AsSummary = g => new TeamSummary(
        g.Id, g.DepartmentId, g.Department.Code, g.Department.Abbreviation, g.Name, g.Description, g.Members.Count);

    public Task<Team?> GetAsync(int id, CancellationToken ct = default)
        => context.Teams.Include(g => g.Members).SingleOrDefaultAsync(g => g.Id == id, ct);

    public Task<TeamSummary?> GetSummaryAsync(int id, CancellationToken ct = default)
        => context.Teams.AsNoTracking().Where(g => g.Id == id).Select(AsSummary).SingleOrDefaultAsync(ct);

    public Task<List<TeamSummary>> ListByDepartmentAsync(int departmentId, Guid? onlyWithMember = null, CancellationToken ct = default)
        => context.Teams.AsNoTracking()
            .Where(g => g.DepartmentId == departmentId)
            .Where(g => onlyWithMember == null || g.Members.Any(m => m.PersonGuid == onlyWithMember))
            .OrderBy(g => g.Name)
            .Select(AsSummary)
            .ToListAsync(ct);

    public Task<List<TeamSummary>> ListOfPersonAsync(Guid personGuid, CancellationToken ct = default)
        => context.Teams.AsNoTracking()
            .Where(g => g.Members.Any(m => m.PersonGuid == personGuid))
            .OrderBy(g => g.Department.Code).ThenBy(g => g.Name)
            .Select(AsSummary)
            .ToListAsync(ct);

    public Task<List<Guid>> GetMemberGuidsAsync(int id, CancellationToken ct = default)
        => context.TeamMembers.Where(m => m.TeamId == id).Select(m => m.PersonGuid).ToListAsync(ct);

    public Task<bool> IsMemberAsync(int id, Guid personGuid, CancellationToken ct = default)
        => context.TeamMembers.AnyAsync(m => m.TeamId == id && m.PersonGuid == personGuid, ct);

    public Task<bool> NameTakenAsync(int departmentId, string name, int? exceptId = null, CancellationToken ct = default)
        => context.Teams.AnyAsync(g => g.DepartmentId == departmentId && g.Name == name && g.Id != exceptId, ct);

    public async Task<List<MemberWork>> CountOpenWorkAsync(
        IReadOnlyCollection<Guid> people, int departmentId, int year, AssignmentVisibilityContext visibility, CancellationToken ct = default)
    {
        if (people.Count == 0)
            return [];

        var now = DateTime.Now;
        var rows = await context.AssignmentPeople.AsNoTracking()
            .Where(p => people.Contains(p.PersonGuid)
                && (p.Relationship == Relationship.Solver || p.Relationship == Relationship.Coworker))
            .Where(p => context.Assignments
                .Where(AssignmentYear.RunsIn(year, now))
                .Where(a => a.State == State.Ongoing)
                .Where(AssignmentVisibility.VisibleTo(visibility, AssignmentVisibility.InDepartment(departmentId)))
                .Where(AssignmentVisibility.InDepartment(departmentId))
                .Any(a => a.Id == p.AssignmentId))
            .Select(p => new { p.PersonGuid, p.AssignmentId, Late = p.Assignment.DateOfExpectedCompletion <= now })
            .Distinct()
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.PersonGuid)
            .Select(g => new MemberWork(g.Key, g.Select(r => r.AssignmentId).Distinct().Count(), g.Where(r => r.Late).Select(r => r.AssignmentId).Distinct().Count()))
            .ToList();
    }

    public void Add(Team team) => context.Teams.Add(team);

    public void Remove(Team team) => context.Teams.Remove(team);

    public Task SaveChangesAsync(CancellationToken ct = default) => context.SaveChangesAsync(ct);
}
