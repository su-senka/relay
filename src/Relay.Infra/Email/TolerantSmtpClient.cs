using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace Relay.Infra.Email;

/// <summary>
/// An SMTP client that survives a refused recipient. MailKit's default throws as soon as the relay refuses
/// one RCPT TO, which fails the mail for everybody. Here the refusal is logged and the others still get the
/// mail. MailKit itself still throws when no recipient at all is accepted, so a fully refused mail fails
/// (and Hangfire retries it).
/// </summary>
internal sealed class TolerantSmtpClient(ILogger<TolerantSmtpClient> logger) : SmtpClient
{
    protected override void OnRecipientNotAccepted(MimeMessage message, MailboxAddress mailbox, SmtpResponse response)
    {
        logger.LogWarning("SMTP refused recipient {Recipient}: {StatusCode} {Response}",
            mailbox.Address, (int)response.StatusCode, response.Response);
    }
}
