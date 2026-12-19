using System.ComponentModel.DataAnnotations;

namespace Relay.Core.Features.Comments.Contracts.Queries.GetComments;

public record GetCommentsRequest
{
    [Required]
    public required int AssignmentId { get; init; }
}
