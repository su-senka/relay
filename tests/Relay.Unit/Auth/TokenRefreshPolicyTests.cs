using Shouldly;
using Relay.Web.Auth;

namespace Relay.Unit.Auth;

public sealed class TokenRefreshPolicyTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 23, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_token_with_240_seconds_left_is_not_refreshed() => TokenRefreshPolicy.IsDue(Now, Now.AddSeconds(240)).ShouldBeFalse();

    [Fact]
    public void A_token_with_59_seconds_left_is_refreshed() => TokenRefreshPolicy.IsDue(Now, Now.AddSeconds(59)).ShouldBeTrue();

    [Fact]
    public void A_failed_refresh_with_30_seconds_left_keeps_the_session() => TokenRefreshPolicy.KeepOnFailure(Now, Now.AddSeconds(30)).ShouldBeTrue();

    [Fact]
    public void A_failed_refresh_after_expiry_rejects_the_session() => TokenRefreshPolicy.KeepOnFailure(Now, Now.AddSeconds(-1)).ShouldBeFalse();
}
