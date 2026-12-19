using FluentValidation;
using Microsoft.Extensions.Options;

namespace Relay.Core.Features.Profile.Commands.SetProfilePhoto;

public class SetProfilePhotoCommandValidator : AbstractValidator<SetProfilePhotoCommand>
{
    public SetProfilePhotoCommandValidator(IOptions<ProfilePhotoOptions> options)
    {
        var max = options.Value.MaxUploadBytes;

        RuleFor(x => x.PersonGuid)
            .NotEmpty()
            .WithMessage("PersonGuid is required");

        RuleFor(x => x.RawImage)
            .NotNull()
            .Must(bytes => bytes is { Length: > 0 })
            .WithMessage("Image must not be empty");

        RuleFor(x => x.RawImage.Length)
            .LessThanOrEqualTo(max)
            .When(x => x.RawImage != null)
            .WithMessage($"Image exceeds the maximum size of {ProfilePhotoOptions.ToDisplayMegabytes(max)} MB");
    }
}
