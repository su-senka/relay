using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Positions.Contracts.Queries.CheckPositionExists;

public record CheckPositionExistsRequest
{
    [Required]
    public required string Abbreviation { get; init; }

    public required int DepartmentId { get; init; }
}
