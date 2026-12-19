namespace Relay.Core.Features.Departments.Contracts.Queries.GetDepartmentById;

public record GetDepartmentByIdResponse
{
    public required DepartmentResponse Department { get; init; }
}
