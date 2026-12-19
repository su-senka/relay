using Relay.Core.Domain.Entities;

namespace Relay.Core.Features.Assignments.Helpers;

public static class AssignmentProgressCalculator
{
    public static int CalculatePercentFinished(IReadOnlyCollection<int> childPercents)
    {
        if (childPercents.Count == 0)
            return 0;

        return (int)Math.Round(
            childPercents.Average(),
            MidpointRounding.AwayFromZero);
    }
}
