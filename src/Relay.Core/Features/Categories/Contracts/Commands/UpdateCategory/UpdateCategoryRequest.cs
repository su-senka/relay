using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Categories.Contracts.Commands.UpdateCategory;

public record UpdateCategoryRequest
{
    public required int Id { get; init; }

    [Required]
    public required string Name { get; init; }

    public required int DepartmentId { get; init; }
}
