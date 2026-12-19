using Relay.Core.Domain.Enums;

namespace Relay.Core.Common.Extensions;

public static class StateExtensions
{
    public static readonly State[] DueDateNotifyable =
    [
        State.Ongoing
    ];

    public static bool IsDueDateNotifyable(this State state) => DueDateNotifyable.Contains(state);
}
