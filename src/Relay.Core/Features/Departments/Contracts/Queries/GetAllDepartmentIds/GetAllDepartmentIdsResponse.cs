namespace Relay.Core.Features.Departments.Contracts.Queries.GetAllDepartmentIds;

public record GetAllDepartmentIdsResponse
{
    public required IReadOnlyList<int> DepartmentIds { get; init; }
}
