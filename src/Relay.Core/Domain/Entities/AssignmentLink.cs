namespace Relay.Core.Domain.Entities;

/// <summary>What a link says about the two tasks. One kind for now; the column keeps typed links possible.</summary>
public enum AssignmentLinkKind
{
    /// <summary>"Related to": symmetric, shown on both sides.</summary>
    Related = 0,
}

/// <summary>
/// "Related to" between two assignments in any department and any year. Stored
/// once per pair, the lower id as A, so A↔B and B↔A are the same row.
/// </summary>
public class AssignmentLink
{
    private AssignmentLink() { }

    public int Id { get; private set; }

    public int AssignmentAId { get; private set; }
    public Assignment AssignmentA { get; private set; } = null!;

    public int AssignmentBId { get; private set; }
    public Assignment AssignmentB { get; private set; } = null!;

    public AssignmentLinkKind Kind { get; private set; }

    public Guid CreatedByGuid { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    public static AssignmentLink Create(int oneId, int otherId, Guid createdByGuid, DateTime createdAtUtc,
        AssignmentLinkKind kind = AssignmentLinkKind.Related)
    {
        if (oneId == otherId)
            throw new ArgumentException("An assignment cannot be linked to itself.", nameof(otherId));

        return new AssignmentLink
        {
            AssignmentAId = Math.Min(oneId, otherId),
            AssignmentBId = Math.Max(oneId, otherId),
            Kind = kind,
            CreatedByGuid = createdByGuid,
            CreatedAtUtc = createdAtUtc,
        };
    }

    /// <summary>The end that is not <paramref name="assignmentId"/>.</summary>
    public int OtherThan(int assignmentId) => assignmentId == AssignmentAId ? AssignmentBId : AssignmentAId;
}
