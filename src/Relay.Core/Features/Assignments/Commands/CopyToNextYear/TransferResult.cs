namespace Relay.Core.Features.Assignments.Commands.CopyToNextYear;

public enum TransferConflictKind
{
    ExistingTarget,

    Reservation,
}

public record TransferConflict(int OriginId, string TargetCode, TransferConflictKind Kind);

public record TransferredAssignment(int OriginId, int NewId, string Code);

public record TransferResult(
    bool Executed,
    IReadOnlyList<TransferConflict> Conflicts,
    IReadOnlyList<TransferredAssignment> Transferred);
