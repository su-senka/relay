using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Positions.Contracts.Commands.UpdatePosition;

public record UpdatePositionRequest
{
    public required int Id { get; init; }

    [Required]
    public required string Abbreviation { get; init; }

    [Required]
    public required string PositionName { get; init; }

    public string ManagerGuid { get; init; } = string.Empty;
}
