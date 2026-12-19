namespace Relay.Core.Features.Departments.Contracts.Queries.GetDepartmentByCode;

public record GetDepartmentByCodeResponse
{
    public required DepartmentResponse Department { get; init; }
}
