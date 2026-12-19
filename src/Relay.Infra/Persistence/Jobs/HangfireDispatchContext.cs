using Hangfire.Server;
using Relay.Core.Common.Jobs;

namespace Relay.Infra.Persistence.Jobs;

public sealed class HangfireDispatchContext : ICurrentDispatchContext, IServerFilter
{
    private readonly AsyncLocal<string?> _current = new();

    public string? DispatchId => _current.Value;

    public IDisposable BeginScope(string dispatchId)
    {
        var previous = _current.Value;
        _current.Value = dispatchId;
        return new Scope(this, previous);
    }

    public void OnPerforming(PerformingContext context)
        => _current.Value = $"job:{context.BackgroundJob.Id}";

    public void OnPerformed(PerformedContext context)
        => _current.Value = null;

    private sealed class Scope(HangfireDispatchContext owner, string? previous) : IDisposable
    {
        public void Dispose() => owner._current.Value = previous;
    }
}
