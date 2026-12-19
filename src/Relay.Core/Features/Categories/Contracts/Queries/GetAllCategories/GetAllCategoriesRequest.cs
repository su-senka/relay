namespace Relay.Core.Features.Categories.Contracts.Queries.GetAllCategories;

public record GetAllCategoriesRequest
{
    public required int DepartmentId { get; init; }
}
