namespace Relay.Core.Features.Departments.Contracts.Queries.SearchDepartments;

public record SearchDepartmentsRequest
{
    public required string Value { get; init; }
    public required int AutoCompleteAmount { get; init; }
}
