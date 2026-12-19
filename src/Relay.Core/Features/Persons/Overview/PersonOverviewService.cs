using Microsoft.Extensions.Logging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Core.Features.Persons.Overview;

public sealed class PersonOverviewService(
    ICurrentUserPrincipal currentUser,
    IUnitOfWork unitOfWork,
    IDepartmentAuthorizationService departmentAuthorization,
    IAssignmentVisibilityResolver visibility,
    IPeopleDirectory directory,
    ILoggerFactory loggerFactory) : IPersonOverviewService
{
    public const int MaxPageSize = 100;

    /// <summary>Audit lines carry this category, so they can be filtered out of the application log.</summary>
    public const string AuditCategory = "Relay.Audit";

    private readonly ILogger _audit = loggerFactory.CreateLogger(AuditCategory);

    public async Task<PersonOverview> GetOverviewAsync(Guid personGuid, int months, int? year, CancellationToken ct = default)
    {
        var (person, context) = await AuthorizeAsync(personGuid);
        var now = DateTime.Now;
        var (start, end) = Window(now, months, year);

        var memberGuids = person.DepartmentId is null
            ? [personGuid]
            : await unitOfWork.PeopleRepository.GetGuidsByDepartmentAsync(person.DepartmentId.Value);
        if (!memberGuids.Contains(personGuid))
            memberGuids.Add(personGuid);

        var rows = await unitOfWork.AssignmentRepository.GetResponsibleWorkAsync(memberGuids, start, context, person.DepartmentId, ct);
        var own = rows.Where(r => r.ResponsibleGuid == personGuid).ToList();

        return new PersonOverview(
            await HeaderAsync(person),
            year is null ? months : 0,
            PersonWorkStats.Compute(own, now, start, end),
            await unitOfWork.AssignmentRepository.CountOngoingCreatedAsync(personGuid, now, context, person.DepartmentId, ct),
            person.DepartmentId is null ? null : DepartmentComparison.Build(rows, now, start, end));
    }

    public async Task<PersonActivity> GetActivityAsync(Guid personGuid, int year, CancellationToken ct = default)
    {
        var (person, context) = await AuthorizeAsync(personGuid);
        var (fromUtc, toUtc) = PersonActivity.Window(year, TimeZoneInfo.Local);
        // Nothing after now: imported or seeded rows can be dated ahead, and a future day would light up.
        var nowUtc = DateTime.UtcNow;
        var stamps = await unitOfWork.AssignmentRepository.GetActivityStampsAsync(
            personGuid, fromUtc, toUtc < nowUtc ? toUtc : nowUtc, context, person.DepartmentId, ct);

        return PersonActivity.Build(year, stamps, TimeZoneInfo.Local);
    }

    public async Task<PersonAssignmentPage> GetAssignmentsAsync(
        Guid personGuid, PersonRole? role, PersonWorkStatus status, int skip, int take, CancellationToken ct = default)
    {
        var (person, context) = await AuthorizeAsync(personGuid);

        return await unitOfWork.AssignmentRepository.GetPersonInvolvementAsync(
            personGuid, role, status, Math.Max(0, skip), Math.Clamp(take, 1, MaxPageSize), DateTime.Now, context, person.DepartmentId, ct);
    }

    public async Task<IReadOnlyList<DepartmentPersonLoad>> GetDepartmentPeopleAsync(int departmentId, CancellationToken ct = default)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true || !await departmentAuthorization.CanAdministerDepartmentAsync(departmentId, user))
            throw new UnauthorizedAccessException("You are not authorized to see this department's people.");

        user.TryGetGuid(out var viewer);
        _audit.LogInformation("AUDIT department-people viewer={Viewer} department={Department}", viewer, departmentId);

        var context = await visibility.ForDepartmentAsync(departmentId, ct);
        var members = await unitOfWork.PeopleRepository.GetGuidsByDepartmentAsync(departmentId);
        var rows = await unitOfWork.AssignmentRepository.GetResponsibleWorkAsync(members, DateTime.MaxValue, context, departmentId, ct);

        var now = DateTime.Now;
        var byPerson = rows.GroupBy(r => r.ResponsibleGuid)
            .ToDictionary(g => g.Key, g => PersonWorkStats.Compute(g.ToList(), now, PersonWorkStats.NoWindowStart, PersonWorkStats.NoWindowEnd));

        var people = new List<DepartmentPersonLoad>(members.Count);
        foreach (var guid in members)
        {
            var name = (await directory.GetPersonAsync(guid)).DisplayName;
            var stats = byPerson.GetValueOrDefault(guid);
            people.Add(new DepartmentPersonLoad(guid, name, stats?.Ongoing ?? 0, stats?.Overdue ?? 0, stats?.DueSoon ?? 0));
        }

        return people.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
    }

    private async Task<(Person Person, Assignments.Authorization.AssignmentVisibilityContext Context)> AuthorizeAsync(Guid personGuid)
    {
        var user = currentUser.Principal;
        if (user?.Identity?.IsAuthenticated != true)
            throw new UnauthorizedAccessException("Authentication required.");

        var person = await unitOfWork.PeopleRepository.GetByGuidWithDepartmentAsync(personGuid);

        var isSelf = user.TryGetGuid(out var me) && me == personGuid;
        var isAdmin = person.DepartmentId is { } departmentId
            ? await departmentAuthorization.CanAdministerDepartmentAsync(departmentId, user)
            : user.IsSuperAdmin();

        if (!isSelf && !isAdmin)
            throw new UnauthorizedAccessException("You are not authorized to see this person's page.");

        // Looking at your own page is not worth a line; looking at someone else's is.
        if (!isSelf)
            _audit.LogInformation("AUDIT person-page viewer={Viewer} subject={Subject} department={Department}", me, personGuid, person.DepartmentId);

        var context = person.DepartmentId is { } id
            ? await visibility.ForDepartmentAsync(id)
            : await visibility.ForCallerAsync();

        return (person, context);
    }

    private async Task<PersonHeader> HeaderAsync(Person person)
    {
        var ad = await directory.GetPersonAsync(person.GUID);
        return new PersonHeader(
            person.GUID,
            ad.DisplayName,
            ad.Email,
            person.DepartmentId,
            person.Department?.Abbreviation is { Length: > 0 } abbreviation ? abbreviation : person.Department?.Code.ToString(),
            person.Department?.DepartmentName);
    }

    private static (DateTime Start, DateTime End) Window(DateTime now, int months, int? year)
    {
        if (year is { } y)
            return (new DateTime(y, 1, 1), new DateTime(y, 12, 31, 23, 59, 59));

        var back = months is 3 or 6 ? months : 12;
        var start = new DateTime(now.Year, now.Month, 1).AddMonths(-(back - 1));
        return (start, now);
    }
}
