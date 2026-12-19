using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Positions.Contracts.Commands.AddPosition;

public record AddPositionRequest
{
    [Required]
    public required string Abbreviation { get; init; }

    [Required]
    public required string PositionName { get; init; }

    public string ManagerGuid { get; init; } = string.Empty;

    public required int DepartmentId { get; init; }
}
