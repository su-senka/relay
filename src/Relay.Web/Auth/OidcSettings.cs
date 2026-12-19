namespace Relay.Web.Auth;

public class OidcSettings
{
    public const string SectionName = "Authentication:Oidc";

    public required string MetadataAddress { get; init; }

    public required string ClientId { get; init; }

    public string? ClientSecret { get; init; }

    public string[] Scopes { get; init; } = ["openid", "profile"];

    public bool RequireHttpsMetadata { get; init; } = true;
}
