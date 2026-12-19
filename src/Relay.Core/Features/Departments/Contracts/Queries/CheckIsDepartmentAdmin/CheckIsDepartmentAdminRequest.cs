namespace Relay.Core.Features.Departments.Contracts.Queries.CheckIsDepartmentAdmin;

public record CheckIsDepartmentAdminRequest
{
    public required string Guid { get; init; }
    public required int DepartmentId { get; init; }
}
