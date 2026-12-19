namespace Relay.Core.Domain.Entities;

/// <summary>
/// When a person last opened a task's detail: My work's "Viewed".
/// One row per person and task, the newest <see cref="KeptPerPerson"/> kept.
/// </summary>
public class AssignmentView
{
    /// <summary>More than the page shows; older rows are dropped on the next view.</summary>
    public const int KeptPerPerson = 50;

    /// <summary>Opening the same task again within this time does not write.</summary>
    public static readonly TimeSpan Throttle = TimeSpan.FromMinutes(1);

    public Guid PersonGuid { get; set; }

    public int AssignmentId { get; set; }
    public Assignment Assignment { get; set; } = null!;

    public DateTime LastViewedAtUtc { get; set; }
}
