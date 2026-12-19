namespace Relay.Core.Features.Departments.Contracts.Queries.CheckIsAnyDepartmentAdmin;

public record CheckIsAnyDepartmentAdminResponse
{
    public required bool IsAnyDepartmentAdmin { get; init; }
}
