using Microsoft.Extensions.Options;
using Relay.Core.Contracts.Wopi;
using Relay.Infra.Wopi;
using Shouldly;

namespace Relay.Unit.Wopi;

public class WopiTokenServiceTests
{
    private static WopiTokenService CreateService(string secret = "unit-test-secret-with-enough-entropy-123456")
        => new(Options.Create(new WopiOptions { TokenSecret = secret }));

    private static WopiTokenPayload CreatePayload(DateTimeOffset? expiresAt = null) => new()
    {
        AttachmentId = 42,
        UserGuid = Guid.Parse("11111111-1111-1111-1111-111111111111"),
        UserName = "Zoë Demo-Admin",
        CanWrite = true,
        ExpiresAt = expiresAt ?? DateTimeOffset.UtcNow.AddMinutes(30)
    };

    [Fact]
    public void IssueAndValidate_RoundTripsPayload()
    {
        var service = CreateService();
        var payload = CreatePayload();

        var validated = service.ValidateToken(service.IssueToken(payload));

        validated.ShouldNotBeNull();
        validated.AttachmentId.ShouldBe(payload.AttachmentId);
        validated.UserGuid.ShouldBe(payload.UserGuid);
        validated.UserName.ShouldBe(payload.UserName);
        validated.CanWrite.ShouldBe(payload.CanWrite);
    }

    [Fact]
    public void ValidateToken_ExpiredToken_ReturnsNull()
    {
        var service = CreateService();
        var token = service.IssueToken(CreatePayload(DateTimeOffset.UtcNow.AddMinutes(-1)));

        service.ValidateToken(token).ShouldBeNull();
    }

    [Fact]
    public void ValidateToken_PayloadSwappedBetweenTokens_ReturnsNull()
    {
        var service = CreateService();
        var tokenA = service.IssueToken(CreatePayload());
        var tokenB = service.IssueToken(CreatePayload() with { AttachmentId = 43 });

        var forged = $"{tokenB.Split('.')[0]}.{tokenA.Split('.')[1]}";

        service.ValidateToken(forged).ShouldBeNull();
    }

    [Fact]
    public void ValidateToken_DifferentSecret_ReturnsNull()
    {
        var token = CreateService("secret-one-abcdefghijklmnopqrstuvwxyz").IssueToken(CreatePayload());

        CreateService("secret-two-abcdefghijklmnopqrstuvwxyz").ValidateToken(token).ShouldBeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("a.b.c")]
    [InlineData("!!!.###")]
    public void ValidateToken_MalformedToken_ReturnsNull(string token)
    {
        CreateService().ValidateToken(token).ShouldBeNull();
    }

    [Fact]
    public void MissingSecret_IssueThrows_ValidateReturnsNull()
    {
        var service = CreateService(secret: "");

        Should.Throw<InvalidOperationException>(() => service.IssueToken(CreatePayload()));
        service.ValidateToken("anything.at-all").ShouldBeNull();
    }
}
