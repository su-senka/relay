namespace Relay.Core.Features.Departments.Contracts.Queries.GetAllDepartmentIds;

public record GetAllDepartmentIdsRequest
{
    public required string Filter { get; init; }
}
