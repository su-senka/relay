using FluentValidation;

namespace Relay.Core.Features.Auditing.Queries.GetAssignmentHistory;

public class GetAssignmentHistoryQueryValidator : AbstractValidator<GetAssignmentHistoryQuery>
{
    public GetAssignmentHistoryQueryValidator()
    {
        RuleFor(x => x.AssignmentId).GreaterThan(0);
        RuleFor(x => x.MaxDaysOld).InclusiveBetween(1, 3650);
        RuleFor(x => x.Take).InclusiveBetween(1, 500);
    }
}
