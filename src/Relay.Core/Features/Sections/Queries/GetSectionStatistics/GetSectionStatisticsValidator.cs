using FluentValidation;

namespace Relay.Core.Features.Sections.Queries.GetSectionStatistics;

public class GetSectionStatisticsValidator : AbstractValidator<GetSectionStatisticsQuery>
{
    public GetSectionStatisticsValidator()
    {
        RuleFor(q => q.Request.Year)
            .GreaterThan(0).WithMessage("Year must be greater than 0");

        RuleFor(q => q.Request.DepartmentId)
            .GreaterThan(0).WithMessage("DepartmentId must be greater than 0");
    }
}
