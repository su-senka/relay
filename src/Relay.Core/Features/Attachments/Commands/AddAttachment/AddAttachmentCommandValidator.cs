using FluentValidation;

namespace Relay.Core.Features.Attachments.Commands.AddAttachment;

public class AddAttachmentCommandValidator : AbstractValidator<AddAttachmentCommand>
{
    public AddAttachmentCommandValidator()
    {
        RuleFor(x => x.File)
            .NotNull()
            .WithMessage("File is required");

        RuleFor(x => x.File.Length)
            .GreaterThan(0)
            .When(x => x.File != null)
            .WithMessage("The file is empty (0 B) and can't be uploaded.");

        RuleFor(x => x.Metadata.AssignmentId)
            .GreaterThan(0)
            .WithMessage("AssignmentId must be greater than 0");

        RuleFor(x => x.Metadata.AuthorGuid)
            .NotEmpty()
            .WithMessage("AuthorGuid is required");
    }
}
