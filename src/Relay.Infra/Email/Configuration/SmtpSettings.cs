namespace Relay.Infra.Email.Configuration;

public class SmtpSettings
{
    public const string SectionName = "SmtpSettings";
    public string Host { get; init; } = string.Empty;
    public int Port { get; init; }
    public List<string> TrustedAuthorities { get; init; } = [];
    public string FromAddress { get; init; } = string.Empty;
    public string FromName { get; init; } = string.Empty;
    public bool Enabled { get; init; }
}
