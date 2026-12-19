namespace Relay.Core.Features.Assignments.Commands.CopyToNextYear;

public enum TransferNoticeKind
{
    /// <summary>The carried number is taken next year, so the task gets <see cref="TransferNotice.Code"/> instead.</summary>
    Renumbered,

    /// <summary>The carried number is reserved next year: the moved task takes it and uses up the reservation.</summary>
    Reservation,
}

/// <summary>What the move will do differently from carrying the number over, shown before it runs.</summary>
public record TransferNotice(int OriginId, string OriginCode, string Code, TransferNoticeKind Kind);

public record TransferredAssignment(int OriginId, int NewId, string Code);

public record TransferResult(
    bool Executed,
    IReadOnlyList<TransferNotice> Notices,
    IReadOnlyList<TransferredAssignment> Transferred);
