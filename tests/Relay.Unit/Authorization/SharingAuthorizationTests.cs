using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.ChangeAssignmentSharing;
using Relay.Core.Features.Assignments.Contracts.Commands.CreateAssignment;

namespace Relay.Unit.Authorization;

/// <summary>SEC-07: who may share a task into a department, on create and afterwards.</summary>
public sealed class SharingAuthorizationTests
{
    private const int OwnDepartment = 1, OtherDepartment = 2, ParentDepartment = 3;
    private const int OwnCode = 111;

    private readonly Guid _caller = Guid.NewGuid();
    private readonly IDepartmentsRepository _departments = Substitute.For<IDepartmentsRepository>();
    private readonly IAssignmentRepository _assignments = Substitute.For<IAssignmentRepository>();
    private readonly IPeopleRepository _people = Substitute.For<IPeopleRepository>();
    private readonly IAssignmentAuthorizationService _auth = Substitute.For<IAssignmentAuthorizationService>();
    private readonly IAssignmentVisibilityResolver _visibility = Substitute.For<IAssignmentVisibilityResolver>();
    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserPrincipal _current = Substitute.For<ICurrentUserPrincipal>();

    public SharingAuthorizationTests()
    {
        _uow.DepartmentRepository.Returns(_departments);
        _uow.AssignmentRepository.Returns(_assignments);
        _uow.PeopleRepository.Returns(_people);
        _departments.GetByDepartmentCodeAsync(OwnCode).Returns(new Relay.Core.Domain.Entities.Department { Id = OwnDepartment, Code = OwnCode });
        _people.GetByGuidWithDepartmentAsync(_caller).Returns(new Person { GUID = _caller, DepartmentId = OwnDepartment });
        _auth.CanEditAssignmentAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>()).Returns(true);
        // Who may create at all is CreateAuthorizationTests' business; here only where it is shared.
        _auth.CanCreateTopLevelAsync(Arg.Any<ClaimsPrincipal>()).Returns(true);
        _auth.CanCreateSubAssignmentAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>()).Returns(true);
    }

    private void SignIn(bool superAdmin = false)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, _caller.ToString()), new(Relay.Core.Extensions.RelayClaimTypes.Department, OwnCode.ToString())];
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        _current.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
    }

    private async Task<bool> Create(int? parentId, params int[] departmentIds)
    {
        var request = new CreateAssignmentRequest { ParentId = parentId, DepartmentIds = [.. departmentIds] };
        var result = await new CreateAssignmentAuthorizer(_current, _auth, _uow).AuthorizeAsync(
            new CreateAssignmentCommand(request, _caller.ToString(), false, 0), CancellationToken.None);
        return result.IsAuthorized;
    }

    private async Task<bool> Share(int departmentId = OtherDepartment)
    {
        var request = new ChangeAssignmentSharingRequest { AssignmentId = 9, DepartmentId = departmentId };
        var result = await new ChangeAssignmentSharingAuthorizer(_current, _uow, _visibility).AuthorizeAsync(
            new ChangeAssignmentSharingCommand(request, _caller.ToString()), CancellationToken.None);
        return result.IsAuthorized;
    }

    [Fact]
    public async Task Create_into_the_callers_own_department_is_allowed()
    {
        SignIn();
        (await Create(null, OwnDepartment)).ShouldBeTrue();
    }

    [Fact]
    public async Task Create_into_an_extra_department_is_refused_for_a_plain_user()
    {
        SignIn();
        (await Create(null, OwnDepartment, OtherDepartment)).ShouldBeFalse();
    }

    [Fact]
    public async Task Create_into_an_extra_department_is_allowed_for_its_admin()
    {
        SignIn();
        _departments.IsDepartmentAdminAsync(OtherDepartment, _caller).Returns(true);
        (await Create(null, OwnDepartment, OtherDepartment)).ShouldBeTrue();
    }

    [Fact]
    public async Task Create_into_an_extra_department_is_allowed_for_a_super_admin()
    {
        SignIn(superAdmin: true);
        (await Create(null, OwnDepartment, OtherDepartment)).ShouldBeTrue();
    }

    [Fact]
    public async Task A_sub_task_may_name_the_parents_department_even_when_it_is_not_the_callers()
    {
        SignIn();
        _assignments.GetAllDepartmentIdsAsync(5).Returns([ParentDepartment]);
        (await Create(5, ParentDepartment)).ShouldBeTrue();
        (await Create(5, OtherDepartment)).ShouldBeFalse();
    }

    [Fact]
    public async Task Sharing_by_an_editor_who_is_not_admin_of_the_target_is_refused()
    {
        SignIn();
        _visibility.IsVisibleAsync(9, Arg.Any<CancellationToken>()).Returns(true);
        (await Share()).ShouldBeFalse();
    }

    [Fact]
    public async Task Sharing_by_the_admin_of_the_target_is_allowed_when_the_task_is_visible()
    {
        SignIn();
        _departments.IsDepartmentAdminAsync(OtherDepartment, _caller).Returns(true);
        _visibility.IsVisibleAsync(9, Arg.Any<CancellationToken>()).Returns(true);
        (await Share()).ShouldBeTrue();
    }

    [Fact]
    public async Task Sharing_by_the_admin_of_the_target_is_refused_when_the_task_is_hidden()
    {
        SignIn();
        _departments.IsDepartmentAdminAsync(OtherDepartment, _caller).Returns(true);
        _visibility.IsVisibleAsync(9, Arg.Any<CancellationToken>()).Returns(false);
        (await Share()).ShouldBeFalse();
    }

    [Fact]
    public async Task Sharing_by_a_super_admin_is_allowed()
    {
        SignIn(superAdmin: true);
        (await Share()).ShouldBeTrue();
    }
}
