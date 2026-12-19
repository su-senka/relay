using FluentValidation;

namespace Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

public class GetPagedAttachmentsQueryValidator : AbstractValidator<GetPagedAttachmentsQuery>
{
    public GetPagedAttachmentsQueryValidator()
    {
        RuleFor(x => x.Filters)
            .NotNull()
            .WithMessage("Filters must not be null");
    }
}
