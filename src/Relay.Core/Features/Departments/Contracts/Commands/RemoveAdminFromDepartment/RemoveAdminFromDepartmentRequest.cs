namespace Relay.Core.Features.Departments.Contracts.Commands.RemoveAdminFromDepartment;

public record RemoveAdminFromDepartmentRequest
{
    public required int DepartmentId { get; init; }
    public required string AdminGuid { get; init; }
}
