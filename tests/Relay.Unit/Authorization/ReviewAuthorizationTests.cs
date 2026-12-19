using System.Security.Claims;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.ReviewAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.ReviewAssignment;

namespace Relay.Unit.Authorization;

public sealed class CanApproveReviewTests
{
    private static ClaimsPrincipal UserWithGuid(Guid g, int? department = null, bool superAdmin = false)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, g.ToString()) };
        if (department is { } u)
            claims.Add(new Claim(Relay.Core.Extensions.RelayClaimTypes.Department, u.ToString()));
        if (superAdmin)
            claims.Add(new Claim(ClaimTypes.Role, "SuperAdministrator"));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    private static (AssignmentAuthorizationService Sut, IUnitOfWork Uow, IDepartmentsRepository Departments, IAssignmentRepository Assignments) Build()
    {
        var departments = Substitute.For<IDepartmentsRepository>();
        var assignments = Substitute.For<IAssignmentRepository>();
        var uow = Substitute.For<IUnitOfWork>();
        uow.DepartmentRepository.Returns(departments);
        uow.AssignmentRepository.Returns(assignments);
        return (new AssignmentAuthorizationService(uow), uow, departments, assignments);
    }

    [Fact]
    public async Task Responsible_IsAllowed()
    {
        var caller = Guid.NewGuid();
        var (sut, _, departments, assignments) = Build();
        departments.IsDepartmentAdminAsync(Arg.Any<int>(), Arg.Any<Guid>()).Returns(false);
        assignments.GetReviewApproversAsync(5).Returns(new ReviewApprovers(ResponsibleGuid: caller));

        (await sut.CanApproveReviewAsync(5, UserWithGuid(caller))).ShouldBeTrue();
    }

    [Fact]
    public async Task NonResponsibleUser_IsDenied()
    {
        var (sut, _, departments, assignments) = Build();
        departments.IsDepartmentAdminAsync(Arg.Any<int>(), Arg.Any<Guid>()).Returns(false);
        assignments.GetReviewApproversAsync(5).Returns(new ReviewApprovers(ResponsibleGuid: Guid.NewGuid()));

        (await sut.CanApproveReviewAsync(5, UserWithGuid(Guid.NewGuid()))).ShouldBeFalse();
    }

    [Fact]
    public async Task MissingAssignment_IsDenied()
    {
        var (sut, _, departments, assignments) = Build();
        departments.IsDepartmentAdminAsync(Arg.Any<int>(), Arg.Any<Guid>()).Returns(false);
        assignments.GetReviewApproversAsync(5).Returns((ReviewApprovers?)null);

        (await sut.CanApproveReviewAsync(5, UserWithGuid(Guid.NewGuid()))).ShouldBeFalse();
    }

    [Fact]
    public async Task AdminOfTasksDepartment_IsAllowed_WithoutLoadingApprovers()
    {
        var caller = Guid.NewGuid();
        var (sut, _, departments, assignments) = Build();
        assignments.GetDepartmentIdAsync(5).Returns(7);
        departments.IsDepartmentAdminAsync(7, caller).Returns(true);

        (await sut.CanApproveReviewAsync(5, UserWithGuid(caller))).ShouldBeTrue();
        await assignments.DidNotReceive().GetReviewApproversAsync(Arg.Any<int>());
    }

    [Fact]
    public async Task AdminOfClaimedDepartment_IsDenied_OnTaskOfAnotherDepartment()
    {
        var caller = Guid.NewGuid();
        var (sut, _, departments, assignments) = Build();
        assignments.GetDepartmentIdAsync(5).Returns(8);
        departments.IsDepartmentAdminAsync(7, caller).Returns(true);
        assignments.GetReviewApproversAsync(5).Returns(new ReviewApprovers(ResponsibleGuid: Guid.NewGuid()));

        (await sut.CanApproveReviewAsync(5, UserWithGuid(caller, department: 7))).ShouldBeFalse();
    }

    [Fact]
    public async Task SuperAdmin_IsAllowed()
    {
        var (sut, _, _, assignments) = Build();

        (await sut.CanApproveReviewAsync(5, UserWithGuid(Guid.NewGuid(), superAdmin: true))).ShouldBeTrue();
        await assignments.DidNotReceive().GetReviewApproversAsync(Arg.Any<int>());
    }
}

public sealed class ReviewAssignmentAuthorizerTests
{
    private static ClaimsPrincipal Authenticated() => new(new ClaimsIdentity(authenticationType: "test"));

    private static ICurrentUserPrincipal PrincipalOf(ClaimsPrincipal? user)
    {
        var p = Substitute.For<ICurrentUserPrincipal>();
        p.Principal.Returns(user);
        return p;
    }

    private static ReviewAssignmentCommand Command(ReviewAction action) =>
        new(new ReviewAssignmentRequest { Id = 5, Action = action, RowVersion = [1] }, Guid.NewGuid().ToString());

    [Fact]
    public async Task Submit_UsesSubmitPolicy()
    {
        var user = Authenticated();
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        authz.CanSubmitForReviewAsync(5, user).Returns(true);
        var sut = new ReviewAssignmentAuthorizer(PrincipalOf(user), authz);

        (await sut.AuthorizeAsync(Command(ReviewAction.Submit), CancellationToken.None)).IsAuthorized.ShouldBeTrue();
        await authz.Received(1).CanSubmitForReviewAsync(5, user);
        await authz.DidNotReceive().CanApproveReviewAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
    }

    [Fact]
    public async Task Approve_UsesApproverPolicy()
    {
        var user = Authenticated();
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        authz.CanApproveReviewAsync(5, user).Returns(true);
        var sut = new ReviewAssignmentAuthorizer(PrincipalOf(user), authz);

        (await sut.AuthorizeAsync(Command(ReviewAction.Approve), CancellationToken.None)).IsAuthorized.ShouldBeTrue();
        await authz.Received(1).CanApproveReviewAsync(5, user);
        await authz.DidNotReceive().CanEditAssignmentAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
    }

    [Fact]
    public async Task Reject_UsesApproverPolicy_AndDenies_WhenNotApprover()
    {
        var user = Authenticated();
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        authz.CanApproveReviewAsync(5, user).Returns(false);
        var sut = new ReviewAssignmentAuthorizer(PrincipalOf(user), authz);

        (await sut.AuthorizeAsync(Command(ReviewAction.Reject), CancellationToken.None)).IsAuthorized.ShouldBeFalse();
        await authz.Received(1).CanApproveReviewAsync(5, user);
    }

    [Fact]
    public async Task Unauthenticated_IsDenied_WithoutCallingService()
    {
        var authz = Substitute.For<IAssignmentAuthorizationService>();
        var sut = new ReviewAssignmentAuthorizer(PrincipalOf(null), authz);

        (await sut.AuthorizeAsync(Command(ReviewAction.Approve), CancellationToken.None)).IsAuthorized.ShouldBeFalse();
        await authz.DidNotReceive().CanApproveReviewAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
        await authz.DidNotReceive().CanSubmitForReviewAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
    }
}
