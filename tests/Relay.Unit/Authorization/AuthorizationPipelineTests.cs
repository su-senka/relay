using System.Security.Claims;
using Relay.Core.Common.Messaging;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.DeleteAssignment;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Commands.Links;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Contracts.Commands.InlineEdit;

namespace Relay.Unit.Authorization;

public sealed class AuthorizationBehaviorTests
{
    public sealed record Ping(string Msg) : IRequest<string>;

    private static RequestHandlerDelegate<string> Next(Action onCalled) =>
        _ =>
        {
            onCalled();
            return Task.FromResult("handled");
        };

    [Fact]
    public async Task NoAuthorizers_PassesThrough()
    {
        var called = false;
        var behavior = new AuthorizationBehavior<Ping, string>([]);

        var result = await behavior.Handle(new Ping("hi"), Next(() => called = true), CancellationToken.None);

        called.ShouldBeTrue();
        result.ShouldBe("handled");
    }

    [Fact]
    public async Task AuthorizerDenies_Throws_AndDoesNotReachHandler()
    {
        var called = false;
        var authorizer = Substitute.For<IAuthorizer<Ping>>();
        authorizer.AuthorizeAsync(Arg.Any<Ping>(), Arg.Any<CancellationToken>())
            .Returns(AuthorizationResult.Fail("nope"));
        var behavior = new AuthorizationBehavior<Ping, string>([authorizer]);

        var ex = await Should.ThrowAsync<UnauthorizedAccessException>(
            () => behavior.Handle(new Ping("hi"), Next(() => called = true), CancellationToken.None));

        ex.Message.ShouldBe("nope");
        called.ShouldBeFalse();
    }

    [Fact]
    public async Task AllAuthorizersAllow_ReachesHandler()
    {
        var called = false;
        var authorizer = Substitute.For<IAuthorizer<Ping>>();
        authorizer.AuthorizeAsync(Arg.Any<Ping>(), Arg.Any<CancellationToken>())
            .Returns(AuthorizationResult.Success());
        var behavior = new AuthorizationBehavior<Ping, string>([authorizer]);

        await behavior.Handle(new Ping("hi"), Next(() => called = true), CancellationToken.None);

        called.ShouldBeTrue();
    }
}

public sealed class AssignmentAuthorizerTests
{
    private static ClaimsPrincipal Authenticated() => new(new ClaimsIdentity(authenticationType: "test"));
    private static ClaimsPrincipal Anonymous() => new(new ClaimsIdentity());

    [Fact]
    public async Task Delete_Unauthenticated_FailsWithoutQueryingPolicy()
    {
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(Anonymous());
        var service = Substitute.For<IAssignmentAuthorizationService>();
        var sut = new DeleteAssignmentAuthorizer(principal, service);

        var result = await sut.AuthorizeAsync(new DeleteAssignmentCommand(5), CancellationToken.None);

        result.IsAuthorized.ShouldBeFalse();
        await service.DidNotReceive().CanEditAssignmentAsync(Arg.Any<int>(), Arg.Any<ClaimsPrincipal>());
    }

    [Fact]
    public async Task Delete_DelegatesToPolicy_Allowed()
    {
        var user = Authenticated();
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(user);
        var service = Substitute.For<IAssignmentAuthorizationService>();
        service.CanEditAssignmentAsync(5, user).Returns(true);
        var sut = new DeleteAssignmentAuthorizer(principal, service);

        (await sut.AuthorizeAsync(new DeleteAssignmentCommand(5), CancellationToken.None)).IsAuthorized.ShouldBeTrue();
    }

    [Fact]
    public async Task Delete_DelegatesToPolicy_Denied()
    {
        var user = Authenticated();
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(user);
        var service = Substitute.For<IAssignmentAuthorizationService>();
        service.CanEditAssignmentAsync(5, user).Returns(false);
        var sut = new DeleteAssignmentAuthorizer(principal, service);

        (await sut.AuthorizeAsync(new DeleteAssignmentCommand(5), CancellationToken.None)).IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task Edit_ChecksTheRequestAssignmentId()
    {
        var user = Authenticated();
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(user);
        var service = Substitute.For<IAssignmentAuthorizationService>();
        service.CanEditAssignmentAsync(42, user).Returns(true);
        var sut = new InlineEditAuthorizer(principal, service);

        var command = new PatchAssignmentCommand(42, new PatchAssignmentRequest { Name = new("a", "x") });

        (await sut.AuthorizeAsync(command, CancellationToken.None)).IsAuthorized.ShouldBeTrue();
        await service.Received(1).CanEditAssignmentAsync(42, user);
    }

    [Fact]
    public async Task Edit_RefusesAResponsibleChangeTheCallerMayNotMake()
    {
        var user = Authenticated();
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(user);
        var service = Substitute.For<IAssignmentAuthorizationService>();
        service.CanEditAssignmentAsync(42, user).Returns(true);
        var newOwner = Guid.NewGuid();
        service.CanChangeResponsibleAsync(42, newOwner, user).Returns(false);
        var sut = new InlineEditAuthorizer(principal, service);

        var command = new PatchAssignmentCommand(42, new PatchAssignmentRequest { ResponsibleGuid = new(null, newOwner) });

        (await sut.AuthorizeAsync(command, CancellationToken.None)).IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task Every_inline_edit_needs_the_right_to_edit()
    {
        var user = Authenticated();
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(user);
        var service = Substitute.For<IAssignmentAuthorizationService>();
        service.CanEditAssignmentAsync(42, user).Returns(false);
        var sut = new InlineEditAuthorizer(principal, service);
        var ct = CancellationToken.None;

        (await sut.AuthorizeAsync(new AddAssignmentPersonCommand(42, Guid.NewGuid(), Relationship.Informed), ct)).IsAuthorized.ShouldBeFalse();
        (await sut.AuthorizeAsync(new RemoveAssignmentPersonCommand(42, Guid.NewGuid(), Relationship.Informed), ct)).IsAuthorized.ShouldBeFalse();
        (await sut.AuthorizeAsync(new SetAssignmentSolverCommand(42, Guid.NewGuid()), ct)).IsAuthorized.ShouldBeFalse();
        (await sut.AuthorizeAsync(new AddAssignmentTagCommand(42, "x"), ct)).IsAuthorized.ShouldBeFalse();
        (await sut.AuthorizeAsync(new RemoveAssignmentTagCommand(42, 1), ct)).IsAuthorized.ShouldBeFalse();
        (await sut.AuthorizeAsync(new AddAssignmentSectionCommand(42, 1), ct)).IsAuthorized.ShouldBeFalse();
        (await sut.AuthorizeAsync(new RemoveAssignmentSectionCommand(42, 1), ct)).IsAuthorized.ShouldBeFalse();
    }

    [Fact]
    public async Task A_link_may_be_added_by_whoever_may_edit_either_task()
    {
        var user = Authenticated();
        var principal = Substitute.For<ICurrentUserPrincipal>();
        principal.Principal.Returns(user);
        var service = Substitute.For<IAssignmentAuthorizationService>();
        service.CanEditAssignmentAsync(1, user).Returns(false);
        service.CanEditAssignmentAsync(2, user).Returns(true);
        service.CanEditAssignmentAsync(3, user).Returns(false);
        var sut = new AssignmentLinkAuthorizer(principal, service, Substitute.For<IUnitOfWork>());
        var ct = CancellationToken.None;

        (await sut.AuthorizeAsync(new AddAssignmentLinkCommand(1, 2), ct)).IsAuthorized.ShouldBeTrue();
        (await sut.AuthorizeAsync(new AddAssignmentLinkCommand(2, 1), ct)).IsAuthorized.ShouldBeTrue();
        (await sut.AuthorizeAsync(new AddAssignmentLinkCommand(1, 3), ct)).IsAuthorized.ShouldBeFalse();
    }
}
