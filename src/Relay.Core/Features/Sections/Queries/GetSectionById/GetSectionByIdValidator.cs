using FluentValidation;

namespace Relay.Core.Features.Sections.Queries.GetSectionById;

public class GetSectionByIdValidator : AbstractValidator<GetSectionByIdQuery>
{
    public GetSectionByIdValidator()
    {
        RuleFor(q => q.Id).GreaterThan(0).WithMessage("Id must be greater than 0");
    }
}
