namespace Relay.Core.Features.Departments.Contracts;

public record DepartmentPersonResponse
{
    public required string DisplayName { get; init; }
    public required string GUID { get; init; }
    public required string Username { get; init; }
    public required string Email { get; init; }
}

public record DepartmentConfigResponse
{
    public int Id { get; init; }
    public bool AuthorizeAssignment { get; init; }
}

public record DepartmentResponse
{
    public required int Id { get; init; }
    public required int Code { get; init; }
    public string DepartmentName { get; init; } = string.Empty;
    public string Abbreviation { get; init; } = string.Empty;
    public IReadOnlyList<DepartmentPersonResponse> Admins { get; init; } = [];
    public DepartmentConfigResponse? Config { get; init; }
}
