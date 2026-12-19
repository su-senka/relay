namespace Relay.Core.Features.Departments.Contracts.Queries.GetDepartmentById;

public record GetDepartmentByIdRequest
{
    public required int Id { get; init; }
}
