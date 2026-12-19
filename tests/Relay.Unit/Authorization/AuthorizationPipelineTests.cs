using System.Security.Claims;
using Relay.Core.Common.Messaging;
using NSubstitute;
using Shouldly;
using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.DeleteAssignment;
using Relay.Core.Features.Assignments.Commands.EditAssignment;
using Relay.Core.Features.Assignments.Contracts.Commands.EditAssignment;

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
        var sut = new EditAssignmentAuthorizer(principal, service);

        var command = new EditAssignmentCommand(
            new EditAssignmentRequest { Id = 42, Name = "x" },
            Guid.NewGuid().ToString());

        (await sut.AuthorizeAsync(command, CancellationToken.None)).IsAuthorized.ShouldBeTrue();
        await service.Received(1).CanEditAssignmentAsync(42, user);
    }
}
