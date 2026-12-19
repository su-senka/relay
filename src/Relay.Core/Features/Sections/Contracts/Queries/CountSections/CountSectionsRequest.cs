namespace Relay.Core.Features.Sections.Contracts.Queries.CountSections;

public record CountSectionsRequest
{
    public int DepartmentId { get; init; }
}
