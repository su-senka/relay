using System.Security.Claims;
using Shouldly;
using Relay.Core.Extensions;

namespace Relay.Unit.Extensions;

public sealed class ClaimsPrincipalExtensionsTests
{
    private static ClaimsPrincipal WithClaim(string type, string value)
        => new(new ClaimsIdentity(new[] { new Claim(type, value) }, "test"));

    [Fact]
    public void GetGuid_ReturnsGuid_FromMappedSubjectClaim()
    {
        var guid = Guid.NewGuid();
        var principal = WithClaim(ClaimTypes.NameIdentifier, guid.ToString());

        principal.GetGuid().ShouldBe(guid.ToString());
    }

    [Fact]
    public void GetGuid_ReturnsGuid_FromRawSubClaim()
    {
        var guid = Guid.NewGuid();
        var principal = WithClaim(RelayClaimTypes.Subject, guid.ToString());

        principal.GetGuid().ShouldBe(guid.ToString());
    }

    [Fact]
    public void GetGuid_Throws401Mapped_WhenClaimMissing()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity("test"));

        Should.Throw<MissingIdentityClaimException>(() => principal.GetGuid());
    }

    [Fact]
    public void GetGuid_Throws401Mapped_WhenSubjectIsNotAGuid()
    {
        var principal = WithClaim(ClaimTypes.NameIdentifier, "not-a-guid");

        Should.Throw<MissingIdentityClaimException>(() => principal.GetGuid());
    }

    [Fact]
    public void GetGuid_Throws401Mapped_WhenPrincipalIsNull()
    {
        ClaimsPrincipal? principal = null;

        Should.Throw<MissingIdentityClaimException>(() => principal.GetGuid());
    }

    [Fact]
    public void TryGetGuid_ReturnsTrueAndGuid_FromSubjectClaim()
    {
        var guid = Guid.NewGuid();
        var principal = WithClaim(ClaimTypes.NameIdentifier, guid.ToString());

        principal.TryGetGuid(out var result).ShouldBeTrue();
        result.ShouldBe(guid);
    }

    [Fact]
    public void TryGetGuid_ReturnsFalse_WhenClaimMissing()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity("test"));

        principal.TryGetGuid(out var result).ShouldBeFalse();
        result.ShouldBe(Guid.Empty);
    }

    [Fact]
    public void TryGetGuid_ReturnsFalse_WhenSubjectIsNotAGuid()
    {
        var principal = WithClaim(ClaimTypes.NameIdentifier, "not-a-guid");

        principal.TryGetGuid(out _).ShouldBeFalse();
    }

    [Fact]
    public void TryGetDepartment_ReadsTheDepartmentClaim()
    {
        var principal = WithClaim(RelayClaimTypes.Department, "42");

        principal.TryGetDepartment(out var id).ShouldBeTrue();
        id.ShouldBe(42);
    }

    [Fact]
    public void TryGetDepartment_ReturnsFalse_WithoutDepartmentClaim()
    {
        var principal = new ClaimsPrincipal(new ClaimsIdentity("test"));

        principal.TryGetDepartment(out _).ShouldBeFalse();
    }
}
