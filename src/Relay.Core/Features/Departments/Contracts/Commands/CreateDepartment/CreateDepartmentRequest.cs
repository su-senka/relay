namespace Relay.Core.Features.Departments.Contracts.Commands.CreateDepartment;

public record CreateDepartmentRequest
{
    public required int Code { get; init; }
    public required string DepartmentName { get; init; }
    public required string Abbreviation { get; init; }
}
