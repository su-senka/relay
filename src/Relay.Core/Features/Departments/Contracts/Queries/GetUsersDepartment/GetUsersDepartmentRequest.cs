namespace Relay.Core.Features.Departments.Contracts.Queries.GetUsersDepartment;

public record GetUsersDepartmentRequest
{
    public required string UserGuid { get; init; }
}
