using FluentValidation;

namespace Relay.Core.Features.Attachments.Queries.GetAttachmentDownload;

public class GetAttachmentDownloadQueryValidator : AbstractValidator<GetAttachmentDownloadQuery>
{
    public GetAttachmentDownloadQueryValidator()
    {
        RuleFor(x => x.Id)
            .GreaterThan(0)
            .WithMessage("Id must be greater than 0");
    }
}
