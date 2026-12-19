using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Features.Departments.Authorization;
using Relay.Core.Features.Persons.Commands.SetPersonDepartment;

namespace Relay.Unit.Persons;

public sealed class SetPersonDepartmentAuthorizerTests
{
    private static readonly Guid Caller = Guid.NewGuid();
    private static readonly Guid Target = Guid.NewGuid();
    private const int Mine = 1;
    private const int Theirs = 2;

    private static SetPersonDepartmentAuthorizer Sut(int? targetsDepartment, bool superAdmin = false)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, Caller.ToString())];
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));

        var current = Substitute.For<ICurrentUserPrincipal>();
        current.Principal.Returns(principal);

        var departments = Substitute.For<IDepartmentAuthorizationService>();
        departments.CanAdministerDepartmentAsync(Mine, principal).Returns(true);
        departments.CanAdministerDepartmentAsync(Theirs, principal).Returns(false);

        var unitOfWork = Substitute.For<IUnitOfWork>();
        unitOfWork.PeopleRepository.FindByGuidAsync(Target)
            .Returns(new Person { GUID = Target, DepartmentId = targetsDepartment });

        return new SetPersonDepartmentAuthorizer(current, departments, unitOfWork);
    }

    private static async Task<bool> Allowed(SetPersonDepartmentAuthorizer sut, int? to)
        => (await sut.AuthorizeAsync(new SetPersonDepartmentCommand(Target, to), CancellationToken.None)).IsAuthorized;

    [Fact]
    public async Task A_department_admin_adds_someone_without_a_department_to_theirs()
        => (await Allowed(Sut(targetsDepartment: null), Mine)).ShouldBeTrue();

    [Fact]
    public async Task A_department_admin_cannot_add_to_a_department_they_do_not_administer()
        => (await Allowed(Sut(targetsDepartment: null), Theirs)).ShouldBeFalse();

    [Fact]
    public async Task A_department_admin_cannot_pull_someone_out_of_another_department()
        => (await Allowed(Sut(targetsDepartment: Theirs), Mine)).ShouldBeFalse();

    [Fact]
    public async Task A_department_admin_removes_someone_from_theirs()
        => (await Allowed(Sut(targetsDepartment: Mine), null)).ShouldBeTrue();

    [Fact]
    public async Task A_department_admin_cannot_remove_someone_from_another_department()
        => (await Allowed(Sut(targetsDepartment: Theirs), null)).ShouldBeFalse();

    [Fact]
    public async Task A_super_admin_moves_anyone_anywhere()
        => (await Allowed(Sut(targetsDepartment: Theirs, superAdmin: true), Mine)).ShouldBeTrue();
}
