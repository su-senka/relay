namespace Relay.Core.Common.Jobs;

public interface ICurrentDispatchContext
{
    string? DispatchId { get; }

    IDisposable BeginScope(string dispatchId);
}
