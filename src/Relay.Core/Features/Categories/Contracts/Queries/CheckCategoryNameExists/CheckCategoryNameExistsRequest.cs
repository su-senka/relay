using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Categories.Contracts.Queries.CheckCategoryNameExists;

public record CheckCategoryNameExistsRequest
{
    [Required]
    public required string Name { get; init; }

    public required int DepartmentId { get; init; }
}
