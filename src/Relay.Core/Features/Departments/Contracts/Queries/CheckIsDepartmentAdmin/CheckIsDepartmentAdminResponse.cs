namespace Relay.Core.Features.Departments.Contracts.Queries.CheckIsDepartmentAdmin;

public record CheckIsDepartmentAdminResponse
{
    public required bool IsDepartmentAdmin { get; init; }
}
