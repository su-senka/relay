using FluentValidation;

namespace Relay.Core.Common;

public static class ListPaging
{
    /// <summary>The most rows one list request may ask for. It matches the SPA's PRINT_MAX_ROWS (Print loads
    /// the list in one request) and the export cap.</summary>
    public const int MaxTake = 10_000;

    public const string Invalid = "Invalid paging.";

    /// <summary>Skip is not negative; take is between 1 and <see cref="MaxTake"/>.</summary>
    public static void Apply<T>(AbstractValidator<T> validator, Func<T, (int Skip, int Take)> paging)
    {
        validator.RuleFor(x => paging(x).Skip).GreaterThanOrEqualTo(0).WithName("Skip").WithMessage(Invalid);
        validator.RuleFor(x => paging(x).Take).InclusiveBetween(1, MaxTake).WithName("Take").WithMessage(Invalid);
    }
}
