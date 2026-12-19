namespace Relay.Core.Features.Departments.Contracts.Commands.AddAdminToDepartment;

public record AddAdminToDepartmentRequest
{
    public required string PersonGuid { get; init; }
    public required int DepartmentId { get; init; }
}
