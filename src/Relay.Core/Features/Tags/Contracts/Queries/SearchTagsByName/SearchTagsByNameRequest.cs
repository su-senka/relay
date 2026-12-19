using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Tags.Contracts.Queries.SearchTagsByName;

public record SearchTagsByNameRequest
{
    [Required]
    public required string Name { get; init; }
}
