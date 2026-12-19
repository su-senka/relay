namespace Relay.Core.Features.Sections.Contracts.Queries.GetAllSections;

public record GetAllSectionsRequest
{
    public int DepartmentId { get; init; }
}
