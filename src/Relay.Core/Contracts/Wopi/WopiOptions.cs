namespace Relay.Core.Contracts.Wopi;

public class WopiOptions
{
    public const string SectionName = "Wopi";

    public const string InsecureDevelopmentSecret = "local-dev-wopi-secret-do-not-use-in-prod";

    public const int MinimumSecretLength = 32;

    public string HostBaseUrl { get; set; } = string.Empty;

    public string CollaboraBaseUrl { get; set; } = string.Empty;

    public string TokenSecret { get; set; } = string.Empty;

    public int TokenLifetimeMinutes { get; set; } = 30;

    public string[] AllowedIpRanges { get; set; } = [];

    public string FrontendOrigin { get; set; } = string.Empty;
}
