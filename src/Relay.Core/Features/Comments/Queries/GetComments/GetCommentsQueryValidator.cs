using FluentValidation;

namespace Relay.Core.Features.Comments.Queries.GetComments;

public class GetCommentsQueryValidator : AbstractValidator<GetCommentsQuery>
{
    public GetCommentsQueryValidator()
    {
        RuleFor(x => x.AssignmentId).GreaterThan(0);
    }
}
