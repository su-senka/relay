namespace Relay.Core.Features.Positions.Contracts;

public record PositionPersonResponse
{
    public required string DisplayName { get; init; }
    public required string GUID { get; init; }
    public required string Username { get; init; }
    public required string Email { get; init; }
}

public record PositionDepartmentResponse
{
    public required int Id { get; init; }
    public int Code { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public string Abbreviation { get; init; } = string.Empty;
}

public record PositionResponse
{
    public required int Id { get; init; }

    public required string Abbreviation { get; init; }

    public required string PositionName { get; init; }

    public PositionPersonResponse? Manager { get; init; }

    public PositionDepartmentResponse? Department { get; init; }
}
