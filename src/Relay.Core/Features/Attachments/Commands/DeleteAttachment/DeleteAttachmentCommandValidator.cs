using FluentValidation;

namespace Relay.Core.Features.Attachments.Commands.DeleteAttachment;

public class DeleteAttachmentCommandValidator : AbstractValidator<DeleteAttachmentCommand>
{
    public DeleteAttachmentCommandValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Id must be greater than 0");

        RuleFor(x => x.UserGuid)
            .NotEmpty()
            .WithMessage("UserGuid is required");
    }
}
