namespace Relay.Core.Features.Departments.Contracts.Queries.GetUsersDepartment;

public record GetUsersDepartmentResponse
{
    public DepartmentResponse? Department { get; init; }
}
