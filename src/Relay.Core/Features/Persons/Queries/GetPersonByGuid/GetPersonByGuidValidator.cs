using FluentValidation;

namespace Relay.Core.Features.Persons.Queries.GetPersonByGuid;

public class GetPersonByGuidValidator : AbstractValidator<GetPersonByGuidQuery>
{
    public GetPersonByGuidValidator()
    {
        RuleFor(q => q.Guid)
            .NotEmpty().WithMessage("Guid is required")
            .Length(36).WithMessage("Guid must be a valid format");
    }
}
