namespace Relay.Core.Features.Persons.Contracts.Queries.CheckIsManager;

public record CheckIsManagerRequest
{
    public int DepartmentId { get; init; }
}
