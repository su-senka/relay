using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;
using Shouldly;
using Relay.Core;
using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Messaging;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Features.Assignments.Commands.CopyToNextYear;
using Relay.Core.Features.Assignments.Commands.CreateAssignment;
using Relay.Core.Features.Assignments.Commands.DeleteAssignment;
using Relay.Core.Features.Sections.Commands.UpdateSection;
using Relay.Core.Features.Comments.Commands.RemoveComment;
using Relay.Core.Features.Departments.Commands.CreateDepartment;

namespace Relay.Unit.Authorization;

public sealed class AuthorizerRegistrationTests
{
    private static ServiceProvider BuildProvider()
    {
        var configuration = new ConfigurationBuilder().Build();
        var services = new ServiceCollection();
        services.AddApplication(configuration);

        services.AddScoped(_ => Substitute.For<ICurrentUserPrincipal>());
        services.AddScoped(_ => Substitute.For<IUnitOfWork>());
        services.AddScoped(_ => Substitute.For<ITeamRepository>());

        return services.BuildServiceProvider();
    }

    [Fact]
    public void CreateDepartmentCommand_HasRegisteredAuthorizer()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetServices<IAuthorizer<CreateDepartmentCommand>>().ShouldNotBeEmpty();
    }

    [Fact]
    public void DeleteAssignmentCommand_HasRegisteredAuthorizer()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetServices<IAuthorizer<DeleteAssignmentCommand>>().ShouldNotBeEmpty();
    }

    [Fact]
    public void CopyToNextYearCommand_HasRegisteredAuthorizer()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetServices<IAuthorizer<CopyToNextYearCommand>>().ShouldNotBeEmpty();
    }

    [Fact]
    public void CreateAssignmentCommand_HasRegisteredAuthorizer()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetServices<IAuthorizer<CreateAssignmentCommand>>().ShouldNotBeEmpty();
    }

    [Fact]
    public void EveryCommand_IsPipelineAuthorized_OrExplicitlySelfAuthorized()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var commandTypes = typeof(CreateAssignmentCommand).Assembly.GetTypes()
            .Where(t => t is { IsAbstract: false, IsInterface: false }
                        && t.Name.EndsWith("Command", StringComparison.Ordinal)
                        && typeof(Relay.Core.Common.Messaging.IBaseRequest).IsAssignableFrom(t));

        var offenders = commandTypes
            .Where(t =>
                !scope.ServiceProvider.GetServices(typeof(IAuthorizer<>).MakeGenericType(t)).Any()
                && !typeof(ISelfAuthorizedCommand).IsAssignableFrom(t))
            .Select(t => t.Name)
            .ToList();

        offenders.ShouldBeEmpty(
            $"commands lacking both an authorizer and the ISelfAuthorizedCommand marker: {string.Join(", ", offenders)}");
    }

    [Fact]
    public void EntityResolvingAndCommentCommands_HaveRegisteredAuthorizers()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        scope.ServiceProvider.GetServices<IAuthorizer<UpdateSectionCommand>>().ShouldNotBeEmpty();
        scope.ServiceProvider.GetServices<IAuthorizer<RemoveCommentCommand>>().ShouldNotBeEmpty();
    }

    [Fact]
    public void AuthorizationBehavior_IsRegistered_AsPipelineBehavior()
    {
        using var provider = BuildProvider();
        using var scope = provider.CreateScope();

        var behaviors = scope.ServiceProvider
            .GetServices<Relay.Core.Common.Messaging.IPipelineBehavior<DeleteAssignmentCommand, Relay.Core.Common.Messaging.Nothing>>()
            .ToList();

        behaviors.ShouldContain(b => b is AuthorizationBehavior<DeleteAssignmentCommand, Relay.Core.Common.Messaging.Nothing>);
    }

    public record VoidGuardedCommand : Relay.Core.Common.Messaging.IRequest;

    public sealed class VoidGuardedHandler : Relay.Core.Common.Messaging.IRequestHandler<VoidGuardedCommand>
    {
        public Task Handle(VoidGuardedCommand request, CancellationToken cancellationToken) => Task.CompletedTask;
    }

    public sealed class DenyingVoidAuthorizer : IAuthorizer<VoidGuardedCommand>
    {
        public Task<AuthorizationResult> AuthorizeAsync(VoidGuardedCommand request, CancellationToken cancellationToken)
            => Task.FromResult(AuthorizationResult.Fail("denied"));
    }

    // Driven through a real mediator rather than asserting registration: MediatR does not treat
    // a bare IRequest as IRequest<Nothing>, so a behaviour constrained to IRequest<TResponse> can be
    // registered and still never run for a void command.
    [Fact]
    public async Task VoidCommand_AuthorizerActuallyRuns_ThroughRealMediator()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMessaging(typeof(VoidGuardedCommand).Assembly);
        services.AddTransient(typeof(Relay.Core.Common.Messaging.IPipelineBehavior<,>), typeof(AuthorizationBehavior<,>));
        services.AddScoped<IAuthorizer<VoidGuardedCommand>, DenyingVoidAuthorizer>();

        await using var provider = services.BuildServiceProvider();
        var mediator = provider.GetRequiredService<Relay.Core.Common.Messaging.IMediator>();

        await Should.ThrowAsync<UnauthorizedAccessException>(() => mediator.Send(new VoidGuardedCommand()));
    }
}
