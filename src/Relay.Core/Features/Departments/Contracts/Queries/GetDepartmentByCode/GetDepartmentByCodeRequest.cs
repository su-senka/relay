namespace Relay.Core.Features.Departments.Contracts.Queries.GetDepartmentByCode;

public record GetDepartmentByCodeRequest
{
    public required int DepartmentCode { get; init; }
}
