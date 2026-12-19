namespace Relay.Core.Common.Behaviors;

public sealed class AuthorizationResult
{
    public bool IsAuthorized { get; }
    public string? FailureReason { get; }

    private AuthorizationResult(bool isAuthorized, string? failureReason)
    {
        IsAuthorized = isAuthorized;
        FailureReason = failureReason;
    }

    public static AuthorizationResult Success() => new(true, null);

    public static AuthorizationResult Fail(string reason) => new(false, reason);
}
