using Relay.Core.Contracts.Push;

namespace Relay.Infra.Push;

// Placeholder until Web Push lands: the outbox still records push messages, nothing is sent.
public sealed class NoOpPushNotificationDispatcher : IPushNotificationDispatcher
{
    public Task DispatchAsync(
        IReadOnlyCollection<Guid> recipientIds,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data,
        CancellationToken cancellationToken = default) => Task.CompletedTask;
}
