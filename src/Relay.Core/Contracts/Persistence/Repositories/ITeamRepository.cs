using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Teams;

namespace Relay.Core.Contracts.Persistence.Repositories;

/// <summary>"Teams".</summary>
public interface ITeamRepository
{
    /// <summary>The team with its members, tracked for a change.</summary>
    Task<Team?> GetAsync(int id, CancellationToken ct = default);

    Task<TeamSummary?> GetSummaryAsync(int id, CancellationToken ct = default);

    /// <summary>The department's teams by name; with <paramref name="onlyWithMember"/>, only those that person is in.</summary>
    Task<List<TeamSummary>> ListByDepartmentAsync(int departmentId, Guid? onlyWithMember = null, CancellationToken ct = default);

    /// <summary>Every team the person is in, any department.</summary>
    Task<List<TeamSummary>> ListOfPersonAsync(Guid personGuid, CancellationToken ct = default);

    Task<List<Guid>> GetMemberGuidsAsync(int id, CancellationToken ct = default);

    Task<bool> IsMemberAsync(int id, Guid personGuid, CancellationToken ct = default);

    /// <summary>Whether the department has another team of this name (compared as the database compares, without case).</summary>
    Task<bool> NameTakenAsync(int departmentId, string name, int? exceptId = null, CancellationToken ct = default);

    /// <summary>
    /// Each person's tasks in Ongoing as Solver or Coworker, in the department (its own or shared to
    /// it) and year, the viewer may open; and how many of them are past their deadline.
    /// </summary>
    Task<List<MemberWork>> CountOpenWorkAsync(
        IReadOnlyCollection<Guid> people, int departmentId, int year, AssignmentVisibilityContext visibility, CancellationToken ct = default);

    void Add(Team team);

    void Remove(Team team);

    Task SaveChangesAsync(CancellationToken ct = default);
}
