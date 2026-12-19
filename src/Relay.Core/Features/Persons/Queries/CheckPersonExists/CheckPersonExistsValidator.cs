using FluentValidation;

namespace Relay.Core.Features.Persons.Queries.CheckPersonExists;

public class CheckPersonExistsValidator : AbstractValidator<CheckPersonExistsQuery>
{
    public CheckPersonExistsValidator()
    {
        RuleFor(q => q.Guid)
            .NotEmpty().WithMessage("Guid is required");
    }
}
