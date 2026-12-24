using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using MimeKit;

namespace Relay.Infra.Email;

/// <summary>
/// A send that survives a refused recipient. MailKit's default throws as soon as the relay refuses one
/// RCPT TO, which fails the mail for everybody. Here the refusal is logged and the others still get the
/// mail. MailKit itself still throws when no recipient at all is accepted, so a fully refused mail fails
/// (and Hangfire retries it).
/// </summary>
internal sealed class TolerantSendRequest(MimeMessage message, ILogger logger) : SmtpSendRequest(message)
{
    public override void OnRecipientNotAccepted(MailboxAddress recipient, SmtpResponse response)
    {
        logger.LogWarning("SMTP refused recipient {Recipient}: {StatusCode} {Response}",
            recipient.Address, (int)response.StatusCode, response.ResponseText);
    }
}
