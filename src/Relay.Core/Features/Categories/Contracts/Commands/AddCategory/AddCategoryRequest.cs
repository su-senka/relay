using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Categories.Contracts.Commands.AddCategory;

public record AddCategoryRequest
{
    [Required]
    public required string Name { get; init; }

    public required int DepartmentId { get; init; }
}
