namespace Relay.Core.Features.Persons.Overview;

/// <summary>
/// The person page and the department's people list. Open to the person themselves and to the admins of
/// their department (super-admins: anyone); every assignment it reads passes the usual visibility rule
/// for the viewer, so it opens no new route to data.
/// </summary>
public interface IPersonOverviewService
{
    /// <param name="months">3, 6 or 12 months back from now; ignored when <paramref name="year"/> is given.</param>
    Task<PersonOverview> GetOverviewAsync(Guid personGuid, int months, int? year, CancellationToken ct = default);

    /// <summary>The person's activity per day of <paramref name="year"/> (the calendar on My work and the person page).</summary>
    Task<PersonActivity> GetActivityAsync(Guid personGuid, int year, CancellationToken ct = default);

    Task<PersonAssignmentPage> GetAssignmentsAsync(
        Guid personGuid, PersonRole? role, PersonWorkStatus status, int skip, int take, CancellationToken ct = default);

    Task<IReadOnlyList<DepartmentPersonLoad>> GetDepartmentPeopleAsync(int departmentId, CancellationToken ct = default);
}
