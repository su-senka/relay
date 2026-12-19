using Relay.Core.Features.Persons.Contracts;

namespace Relay.Core.Features.Reservations.Contracts;

public record ReservationResponse
{
    public required Guid Guid { get; init; }

    public required short Number { get; init; }

    public required int DepartmentId { get; init; }

    public required int Year { get; init; }

    public required PersonResponse Owner { get; init; }

    public string Note { get; init; } = string.Empty;

    public int? AssignmentId { get; init; }

    public string AssignmentName { get; init; } = string.Empty;
}
