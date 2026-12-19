namespace Relay.Core.Contracts.Push;

public interface IPushNotificationDispatcher
{
    Task DispatchAsync(
        IReadOnlyCollection<Guid> recipientIds,
        string title,
        string body,
        IReadOnlyDictionary<string, string>? data,
        CancellationToken cancellationToken = default);
}
