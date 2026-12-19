using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;

namespace Relay.Core.Features.Notifications;

/// <summary>
/// Who a notice about a task goes to, built the same way for every notice:
/// its people by role, its Responsible, each person's per-task switch, never whoever did it. Mail and in-app use the
/// one list this returns. In order of first mention, no duplicates, never <see cref="Guid.Empty"/>. Someone left
/// out (by <c>Except</c> or <c>Wanting</c>) stays out when a later step adds them again.
/// </summary>
internal sealed class Recipients
{
    private readonly Assignment _assignment;
    private readonly List<Guid> _people = [];
    private readonly HashSet<Guid> _seen = [];

    private Recipients(Assignment assignment) => _assignment = assignment;

    public static Recipients Of(Assignment assignment) => new(assignment);

    /// <summary>Everyone on the task: Solver, Coworker, Informed.</summary>
    public Recipients Participants() => Add(_assignment.AssignmentPeople.Select(p => p.PersonGuid));

    public Recipients Roles(params Relationship[] roles)
        => Add(_assignment.AssignmentPeople.Where(p => roles.Contains(p.Relationship)).Select(p => p.PersonGuid));

    /// <summary>The Responsible.</summary>
    public Recipients Owner() => Add([_assignment.ResponsibleGuid]);

    public Recipients Add(IEnumerable<Guid> people)
    {
        foreach (var guid in people)
            if (guid != Guid.Empty && _seen.Add(guid))
                _people.Add(guid);
        return this;
    }

    /// <summary>Leaves out whoever switched <paramref name="flag"/> off for this task.</summary>
    public Recipients Wanting(NotificationSettingFlags flag)
    {
        var settings = _assignment.NotificationSettings.ToDictionary(x => x.UserId, x => x.Settings);
        _people.RemoveAll(g => settings.TryGetValue(g, out var s) && !s.HasFlag(flag));
        return this;
    }

    public Recipients Except(Guid person) => Except([person]);

    public Recipients Except(IEnumerable<Guid> people)
    {
        var set = people.ToHashSet();
        _people.RemoveAll(set.Contains);
        _seen.UnionWith(set);
        return this;
    }

    public List<Guid> ToList() => [.. _people];
}
