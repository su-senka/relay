namespace Relay.Core.Features.Departments.Contracts.Queries.SearchDepartments;

public record SearchDepartmentsResponse
{
    public required IReadOnlyList<DepartmentResponse> Departments { get; init; }
}
