namespace Relay.Core.Features.Categories.Contracts.Queries.GetAllCategories;

public record GetAllCategoriesResponse
{
    public required IReadOnlyList<CategoryResponse> Categories { get; init; }
}
