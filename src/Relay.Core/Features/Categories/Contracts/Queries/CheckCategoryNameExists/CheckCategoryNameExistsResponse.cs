namespace Relay.Core.Features.Categories.Contracts.Queries.CheckCategoryNameExists;

public record CheckCategoryNameExistsResponse
{
    public required bool Exists { get; init; }
}
