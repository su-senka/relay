namespace Relay.Core.Features.Notifications;

public sealed record PushDispatchMessage(
    IReadOnlyList<Guid> RecipientIds,
    string Title,
    string Body,
    Dictionary<string, string>? Data)
{
    public const string MessageType = "PushDispatch";
}
