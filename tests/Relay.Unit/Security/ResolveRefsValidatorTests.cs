using Shouldly;
using Relay.Core.Features.Refs;

namespace Relay.Unit.Security;

/// <summary>At most 100 ids per resolve.</summary>
public sealed class ResolveRefsValidatorTests
{
    private readonly ResolveRefsQueryValidator _validator = new();

    [Fact]
    public void A_hundred_ids_pass() => _validator.Validate(new ResolveRefsQuery(Enumerable.Range(1, 100).ToList())).IsValid.ShouldBeTrue();

    [Fact]
    public void More_than_a_hundred_are_refused_in_czech()
        => _validator.Validate(new ResolveRefsQuery(Enumerable.Range(1, 101).ToList())).Errors
            .ShouldContain(e => e.ErrorMessage == "Too many references.");

    [Fact]
    public void A_zero_id_is_refused() => _validator.Validate(new ResolveRefsQuery([0])).IsValid.ShouldBeFalse();
}
