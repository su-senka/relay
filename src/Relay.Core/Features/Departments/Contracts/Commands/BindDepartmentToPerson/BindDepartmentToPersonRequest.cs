namespace Relay.Core.Features.Departments.Contracts.Commands.BindDepartmentToPerson;

public record BindDepartmentToPersonRequest
{
    public required string PersonGuid { get; init; }
    public required int DepartmentId { get; init; }
}
