namespace Relay.Core.Features.Departments.Contracts.Queries.CheckIsAnyDepartmentAdmin;

public record CheckIsAnyDepartmentAdminRequest
{
    public required string Guid { get; init; }
}
