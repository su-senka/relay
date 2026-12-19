namespace Relay.Core.Contracts.Email;

public interface IEmailService
{
    Task SendEmailAsync(
        string subject,
        string htmlBody,
        IEnumerable<string> recipients,
        CancellationToken cancellationToken = default);
}
