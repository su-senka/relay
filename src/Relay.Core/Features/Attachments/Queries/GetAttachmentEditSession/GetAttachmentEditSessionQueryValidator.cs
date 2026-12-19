using FluentValidation;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentEditSession;

public class GetAttachmentEditSessionQueryValidator : AbstractValidator<GetAttachmentEditSessionQuery>
{
    public GetAttachmentEditSessionQueryValidator()
    {
        RuleFor(x => x.AttachmentId)
            .GreaterThan(0)
            .WithMessage("AttachmentId must be greater than 0");

        RuleFor(x => x.UserGuid)
            .NotEqual(Guid.Empty)
            .WithMessage("UserGuid must be provided");
    }
}
