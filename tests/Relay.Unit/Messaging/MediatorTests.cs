using Microsoft.Extensions.DependencyInjection;
using Relay.Core.Common.Messaging;
using Shouldly;

namespace Relay.Unit.Messaging;

public sealed class MediatorTests
{
    public sealed record Ping(string Text) : IRequest<string>;

    public sealed class PingHandler(List<string> log) : IRequestHandler<Ping, string>
    {
        public Task<string> Handle(Ping request, CancellationToken cancellationToken)
        {
            log.Add("handler");
            return Task.FromResult(request.Text.ToUpperInvariant());
        }
    }

    public sealed record Fire : IRequest;

    public sealed class FireHandler(List<string> log) : IRequestHandler<Fire>
    {
        public Task Handle(Fire request, CancellationToken cancellationToken)
        {
            log.Add("fired");
            return Task.CompletedTask;
        }
    }

    public sealed record WaitForCancel : IRequest<bool>;

    public sealed class WaitForCancelHandler : IRequestHandler<WaitForCancel, bool>
    {
        public Task<bool> Handle(WaitForCancel request, CancellationToken cancellationToken)
            => Task.FromResult(cancellationToken.IsCancellationRequested);
    }

    public sealed class Outer<TRequest, TResponse>(List<string> log) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            log.Add("outer:before");
            var response = await next();
            log.Add("outer:after");
            return response;
        }
    }

    public sealed class Inner<TRequest, TResponse>(List<string> log) : IPipelineBehavior<TRequest, TResponse>
        where TRequest : notnull
    {
        public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken cancellationToken)
        {
            log.Add("inner:before");
            var response = await next(cancellationToken);
            log.Add("inner:after");
            return response;
        }
    }

    private static (IMediator Mediator, List<string> Log) Build(bool withBehaviors = true)
    {
        var log = new List<string>();
        var services = new ServiceCollection();
        services.AddSingleton(log);
        services.AddMessaging(typeof(MediatorTests).Assembly);
        if (withBehaviors)
        {
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(Outer<,>));
            services.AddTransient(typeof(IPipelineBehavior<,>), typeof(Inner<,>));
        }

        var provider = services.BuildServiceProvider().CreateScope().ServiceProvider;
        return (provider.GetRequiredService<IMediator>(), log);
    }

    [Fact]
    public async Task Send_ReturnsTheHandlersResponse()
    {
        var (mediator, _) = Build(withBehaviors: false);

        (await mediator.Send(new Ping("hi"), TestContext.Current.CancellationToken)).ShouldBe("HI");
    }

    [Fact]
    public async Task Behaviors_RunInRegistrationOrder_FirstRegisteredOutermost()
    {
        var (mediator, log) = Build();

        await mediator.Send(new Ping("x"), TestContext.Current.CancellationToken);

        log.ShouldBe(["outer:before", "inner:before", "handler", "inner:after", "outer:after"]);
    }

    [Fact]
    public async Task VoidRequest_RunsItsHandlerInsideTheBehaviors()
    {
        var (mediator, log) = Build();

        (await mediator.Send(new Fire(), TestContext.Current.CancellationToken)).ShouldBe(Nothing.Value);

        log.ShouldBe(["outer:before", "inner:before", "fired", "inner:after", "outer:after"]);
    }

    [Fact]
    public async Task CallersToken_ReachesTheHandler_WhenABehaviorCallsNextWithoutOne()
    {
        var (mediator, _) = Build();
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        (await mediator.Send(new WaitForCancel(), cts.Token)).ShouldBeTrue();
    }

    [Fact]
    public async Task Send_Throws_ForNullRequest()
    {
        var (mediator, _) = Build(withBehaviors: false);

        await Should.ThrowAsync<ArgumentNullException>(() => mediator.Send<string>(null!, TestContext.Current.CancellationToken));
    }
}
