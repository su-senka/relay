using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Features.Attachments.Authorization;
using Relay.Core.Features.Attachments.Models;
using Relay.Core.Features.Attachments.Queries.GetPagedAttachments;
using Relay.Core.Features.Departments.Authorization;

namespace Relay.Unit.Authorization;

public sealed class GetPagedAttachmentsAuthorizerTests
{
    private static ClaimsPrincipal Authenticated() => new(new ClaimsIdentity(authenticationType: "test"));

    private static ClaimsPrincipal SuperAdmin()
        => new(new ClaimsIdentity([new Claim(ClaimTypes.Role, "SuperAdministrator")], "test"));

    private static ICurrentUserPrincipal PrincipalOf(ClaimsPrincipal? user)
    {
        var p = Substitute.For<ICurrentUserPrincipal>();
        p.Principal.Returns(user);
        return p;
    }

    private static GetPagedAttachmentsQuery QueryFor(int? departmentId)
        => new(new AttachmentGridFiltersBo { DepartmentId = departmentId, Year = 2026, Take = 20 });

    [Fact]
    public async Task Allowed_WhenCallerAdministersTheRequestedDepartment()
    {
        var user = Authenticated();
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(7, user).Returns(true);
        var sut = new GetPagedAttachmentsAuthorizer(PrincipalOf(user), departmentAuth);

        (await sut.AuthorizeAsync(QueryFor(7), CancellationToken.None)).IsAuthorized.ShouldBeTrue();
    }

    [Fact]
    public async Task Denied_ForOrdinaryUser_OrAdminOfAnotherDepartment()
    {
        var user = Authenticated();
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(3, user).Returns(true);
        var sut = new GetPagedAttachmentsAuthorizer(PrincipalOf(user), departmentAuth);

        (await sut.AuthorizeAsync(QueryFor(7), CancellationToken.None)).IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task Denied_WhenUnauthenticated()
    {
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        var sut = new GetPagedAttachmentsAuthorizer(PrincipalOf(null), departmentAuth);

        (await sut.AuthorizeAsync(QueryFor(7), CancellationToken.None)).IsAuthorized.ShouldBeFalse();
        await departmentAuth.DidNotReceiveWithAnyArgs().CanAdministerDepartmentAsync(default, default!);
    }

    [Fact]
    public async Task Denied_WithoutFilters()
    {
        var sut = new GetPagedAttachmentsAuthorizer(PrincipalOf(Authenticated()), Substitute.For<IDepartmentAuthorizationService>());

        (await sut.AuthorizeAsync(new GetPagedAttachmentsQuery(null!), CancellationToken.None)).IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task AllDepartments_AreForSuperAdminsOnly()
    {
        var departmentAuth = Substitute.For<IDepartmentAuthorizationService>();
        departmentAuth.CanAdministerDepartmentAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>()).Returns(true);

        var asDepartmentAdmin = new GetPagedAttachmentsAuthorizer(PrincipalOf(Authenticated()), departmentAuth);
        (await asDepartmentAdmin.AuthorizeAsync(QueryFor(null), CancellationToken.None)).IsAuthorized.ShouldBeFalse();

        var asSuperAdmin = new GetPagedAttachmentsAuthorizer(PrincipalOf(SuperAdmin()), departmentAuth);
        (await asSuperAdmin.AuthorizeAsync(QueryFor(null), CancellationToken.None)).IsAuthorized.ShouldBeTrue();
    }

    [Fact]
    public async Task AllDepartments_AreDenied_WhenUnauthenticated()
    {
        var sut = new GetPagedAttachmentsAuthorizer(PrincipalOf(null), Substitute.For<IDepartmentAuthorizationService>());

        (await sut.AuthorizeAsync(QueryFor(null), CancellationToken.None)).IsAuthorized.ShouldBeFalse();
    }
}
