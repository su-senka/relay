using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Refs;

namespace Relay.Unit.Security;

/// <summary>Which departments' tasks `#` may reference: the sidebar department.</summary>
public sealed class RefScopeTests
{
    private static readonly Guid Caller = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee");
    private const int OwnCode = 1000;
    private const int OwnDepartment = 10;
    private const int AdminDepartment = 20;
    private const int OtherDepartment = 30;

    private readonly IUnitOfWork _uow = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserPrincipal _current = Substitute.For<ICurrentUserPrincipal>();

    public RefScopeTests()
    {
        _uow.DepartmentRepository.GetByDepartmentCodeAsync(OwnCode).Returns(new Relay.Core.Domain.Entities.Department { Id = OwnDepartment });
        _uow.DepartmentRepository.GetAdministeredDepartmentIdsAsync(Caller, Arg.Any<CancellationToken>()).Returns(new List<int>());
    }

    private RefScope Scope(bool superAdmin = false)
    {
        List<Claim> claims = [new(ClaimTypes.NameIdentifier, Caller.ToString()), new(Relay.Core.Extensions.RelayClaimTypes.Department, OwnCode.ToString())];
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        _current.Principal.Returns(new ClaimsPrincipal(new ClaimsIdentity(claims, "test")));
        return new RefScope(_current, _uow);
    }

    [Fact]
    public async Task The_own_department_chosen_is_the_scope()
        => (await Scope().ReferenceableDepartmentIdsAsync(OwnDepartment, CancellationToken.None))!.ShouldBe([OwnDepartment]);

    [Fact]
    public async Task Another_department_chosen_is_refused()
        => await Should.ThrowAsync<UnauthorizedAccessException>(() => Scope().ReferenceableDepartmentIdsAsync(OtherDepartment, CancellationToken.None));

    [Fact]
    public async Task An_admin_may_choose_a_department_they_administer()
    {
        _uow.DepartmentRepository.GetAdministeredDepartmentIdsAsync(Caller, Arg.Any<CancellationToken>()).Returns(new List<int> { AdminDepartment });

        (await Scope().ReferenceableDepartmentIdsAsync(AdminDepartment, CancellationToken.None))!.ShouldBe([AdminDepartment]);
    }

    [Fact]
    public async Task Without_a_chosen_department_the_scope_is_every_department_the_caller_acts_for()
    {
        _uow.DepartmentRepository.GetAdministeredDepartmentIdsAsync(Caller, Arg.Any<CancellationToken>()).Returns(new List<int> { AdminDepartment });

        (await Scope().ReferenceableDepartmentIdsAsync(null, CancellationToken.None))!.OrderBy(u => u).ShouldBe([OwnDepartment, AdminDepartment]);
    }

    [Fact]
    public async Task A_super_admin_may_choose_any_department()
        => (await Scope(superAdmin: true).ReferenceableDepartmentIdsAsync(OtherDepartment, CancellationToken.None))!.ShouldBe([OtherDepartment]);

    [Fact]
    public async Task A_super_admin_saving_may_reference_any_department()
        => (await Scope(superAdmin: true).ReferenceableDepartmentIdsAsync(null, CancellationToken.None)).ShouldBeNull();
}
