using FluentValidation;
using Relay.Core.Common;

namespace Relay.Core.Features.Attachments.Queries.GetPagedAttachments;

public class GetPagedAttachmentsQueryValidator : AbstractValidator<GetPagedAttachmentsQuery>
{
    public GetPagedAttachmentsQueryValidator()
    {
        RuleFor(x => x.Filters)
            .NotNull()
            .WithMessage("Filters must not be null");

        When(x => x.Filters is not null, () =>
        {
            RuleFor(x => x.Filters.Skip).GreaterThanOrEqualTo(0).WithMessage(ListPaging.Invalid);
            RuleFor(x => x.Filters.Take).InclusiveBetween(1, ListPaging.MaxTake).WithMessage(ListPaging.Invalid);
            RuleFor(x => x.Filters.Year).InclusiveBetween(1900, 2100).WithMessage("Year must be between 1900 and 2100");
            RuleFor(x => x.Filters.DepartmentId).GreaterThan(0).When(x => x.Filters.DepartmentId.HasValue)
                .WithMessage("DepartmentId must be positive");
        });
    }
}
