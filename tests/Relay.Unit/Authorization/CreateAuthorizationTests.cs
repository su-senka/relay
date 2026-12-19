using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;

namespace Relay.Unit.Authorization;

/// <summary>
/// Who may create: app admins, and the admins and position holders of a department in
/// it, create anything; everyone else only sub-tasks under a task they are on.
/// </summary>
public sealed class CreateAuthorizationTests
{
    private const int HomeDepartment = 1, OtherDepartment = 2;
    private const int ParentId = 5;

    private readonly Guid _caller = Guid.NewGuid();
    private readonly IDepartmentsRepository _departments = Substitute.For<IDepartmentsRepository>();
    private readonly IAssignmentRepository _assignments = Substitute.For<IAssignmentRepository>();
    private readonly IPeopleRepository _people = Substitute.For<IPeopleRepository>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserPrincipal _current = Substitute.For<ICurrentUserPrincipal>();

    public CreateAuthorizationTests()
    {
        _uow.DepartmentRepository.Returns(_departments);
        _uow.AssignmentRepository.Returns(_assignments);
        _uow.PeopleRepository.Returns(_people);
        _people.GetByGuidWithDepartmentAsync(_caller).Returns(new Person { GUID = _caller, DepartmentId = HomeDepartment });
        _assignments.GetDepartmentIdAsync(ParentId).Returns(HomeDepartment);
        ParentWith(); // nobody on it but a stranger
    }

    private ClaimsPrincipal User(bool superAdmin = false)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, _caller.ToString())];
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        var user = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
        _current.Principal.Returns(user);
        return user;
    }

    private void ParentWith(Relationship? callerAs = null, bool topLevel = false)
    {
        var stranger = new Person { GUID = Guid.NewGuid() };
        var parent = Assignment.Create(
            createdByGuid: stranger.GUID, name: "n", description: "", year: 2026, level: 1,
            parentId: topLevel ? null : 1, categoryId: null, dateStarted: default, dateOfExpectedCompletion: default,
            percentFinished: 0, dateCreated: default);
        parent.Id = ParentId;
        parent.CreatedBy = stranger;
        parent.Responsible = stranger;
        if (callerAs is Relationship relationship)
            parent.AddParticipant(_caller, relationship, new Person { GUID = _caller });
        _assignments.GetByIdAsync(ParentId).Returns(parent);
    }

    private void Admin(int department) => _departments.IsDepartmentAdminAsync(department, _caller).Returns(true);
    private void PositionHolder(int department) => _people.IsPersonManagerOrDeputyAsync(_caller, department).Returns(true);

    private Task<bool> TopLevel(ClaimsPrincipal user) => new AssignmentAuthorizationService(_uow).CanCreateTopLevelAsync(user);
    private Task<bool> Sub(ClaimsPrincipal user) => new AssignmentAuthorizationService(_uow).CanCreateSubAssignmentAsync(ParentId, user);

    // ── Top level ──

    [Fact]
    public async Task A_plain_user_may_not_create_a_top_level_task() => (await TopLevel(User())).ShouldBeFalse();

    [Fact]
    public async Task An_app_admin_may_create_a_top_level_task() => (await TopLevel(User(superAdmin: true))).ShouldBeTrue();

    [Fact]
    public async Task The_admin_of_the_callers_department_may_create_a_top_level_task()
    {
        Admin(HomeDepartment);
        (await TopLevel(User())).ShouldBeTrue();
    }

    [Fact]
    public async Task A_position_holder_of_the_callers_department_may_create_a_top_level_task()
    {
        PositionHolder(HomeDepartment);
        (await TopLevel(User())).ShouldBeTrue();
    }

    [Fact]
    public async Task Admin_or_position_holder_of_another_department_only_is_not_enough_for_a_top_level_task()
    {
        // The task would land in the caller's own department, where they are neither.
        Admin(OtherDepartment);
        PositionHolder(OtherDepartment);
        (await TopLevel(User())).ShouldBeFalse();
    }

    [Fact]
    public async Task A_caller_with_no_people_row_may_not_create_a_top_level_task()
    {
        _people.GetByGuidWithDepartmentAsync(_caller).Returns<Person>(_ => throw new KeyNotFoundException());
        (await TopLevel(User())).ShouldBeFalse();
    }

    // ── Sub-task ──

    [Fact]
    public async Task A_plain_user_not_on_the_parent_may_not_create_a_sub_task() => (await Sub(User())).ShouldBeFalse();

    [Theory]
    [InlineData(Relationship.Solver)]
    [InlineData(Relationship.Coworker)]
    public async Task A_plain_user_on_the_parent_may_create_a_sub_task(Relationship relationship)
    {
        ParentWith(callerAs: relationship);
        (await Sub(User())).ShouldBeTrue();
    }

    [Fact]
    public async Task Informed_on_the_parent_only_reads_so_creates_no_sub_task()
    {
        ParentWith(callerAs: Relationship.Informed);
        (await Sub(User())).ShouldBeFalse();
    }

    [Fact]
    public async Task The_admin_of_the_parents_department_may_create_a_sub_task()
    {
        Admin(HomeDepartment);
        (await Sub(User())).ShouldBeTrue();
    }

    [Fact]
    public async Task A_position_holder_of_the_parents_department_may_create_a_sub_task_at_any_level()
    {
        PositionHolder(HomeDepartment);
        (await Sub(User())).ShouldBeTrue();
    }

    [Fact]
    public async Task A_position_holder_of_another_department_may_not_create_a_sub_task()
    {
        PositionHolder(OtherDepartment);
        (await Sub(User())).ShouldBeFalse();
    }

    [Fact]
    public async Task Under_a_lock_another_position_holder_of_the_department_may_not_create_a_sub_task()
    {
        PositionHolder(HomeDepartment);
        _assignments.IsUnderLockAsync(ParentId).Returns(true);
        (await Sub(User())).ShouldBeFalse();
    }

    // ── The command ──

    [Fact]
    public async Task The_create_command_refuses_a_plain_users_top_level_task()
    {
        User();
        var result = await new CreateAssignmentAuthorizer(_current, new AssignmentAuthorizationService(_uow), _uow)
            .AuthorizeAsync(new CreateAssignmentCommand(new CreateAssignmentRequest { DepartmentIds = [HomeDepartment] }, _caller.ToString(), false, 0), CancellationToken.None);
        result.IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task The_create_command_lets_a_position_holder_create_a_top_level_task()
    {
        User();
        PositionHolder(HomeDepartment);
        var result = await new CreateAssignmentAuthorizer(_current, new AssignmentAuthorizationService(_uow), _uow)
            .AuthorizeAsync(new CreateAssignmentCommand(new CreateAssignmentRequest { DepartmentIds = [HomeDepartment] }, _caller.ToString(), false, 0), CancellationToken.None);
        result.IsAuthorized.ShouldBeTrue();
    }
}
