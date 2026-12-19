using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Relay.Core.Contracts.Email;
using Relay.Infra.Email.Configuration;

namespace Relay.Infra.Email;

public class EmailService(ILogger<EmailService> logger, ISmtpClient smtpClient, IOptions<SmtpSettings> smtpOptions, EmailSettingsStore? settingsStore = null) : IEmailService
{

    public async Task SendEmailAsync(
        string subject,
        string htmlBody,
        IEnumerable<string> recipients,
        CancellationToken cancellationToken = default)
    {
        // Resolved per send: a super-admin can change the mode and allow-list while the app runs.
        var settings = settingsStore?.Apply(smtpOptions.Value) ?? smtpOptions.Value;
        if (!settings.Enabled)
        {
            logger.LogInformation("Email sending is disabled. Skipping email: {Subject}", subject);
            return;
        }

        var recipientList = recipients.ToList();
        if (recipientList.Count == 0)
        {
            logger.LogWarning("No recipients provided for email: {Subject}", subject);
            return;
        }

        // One gate for addresses: blanks and other junk must never reach SMTP, where a single
        // refused recipient would fail the whole message.
        var valid = new List<string>();
        var invalid = new List<string>();
        foreach (var r in recipientList)
        {
            if (IsMailAddress(r, out var address))
            {
                if (!valid.Contains(address, StringComparer.OrdinalIgnoreCase))
                    valid.Add(address);
            }
            else
            {
                invalid.Add(r);
            }
        }

        if (invalid.Count > 0)
        {
            logger.LogWarning(
                "Dropped {Count} recipient(s) that are not mail addresses for: {Subject}. Dropped: {Recipients}",
                invalid.Count, subject, string.Join(", ", invalid));
        }

        if (valid.Count == 0)
        {
            logger.LogWarning("No recipients provided for email: {Subject}", subject);
            return;
        }

        recipientList = valid;

        var allowed = settings.FilterRecipients(recipientList);
        if (allowed.Count < recipientList.Count)
        {
            logger.LogInformation(
                "Recipient filter ({Mode}) dropped {Dropped} of {Total} recipient(s) for: {Subject}. Dropped: {Recipients}",
                settings.RecipientFilter, recipientList.Count - allowed.Count, recipientList.Count, subject,
                string.Join(", ", recipientList.Except(allowed, StringComparer.OrdinalIgnoreCase)));
        }

        if (allowed.Count == 0)
            return;

        recipientList = allowed;

        try
        {
            var message = BuildMimeMessage(settings, subject, htmlBody, recipientList);
            await SendToSmtpAsync(settings, message, cancellationToken);
            logger.LogInformation("Email sent successfully to {Count} recipient(s): {Subject}", recipientList.Count, subject);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send email to {Recipients}. Subject: {Subject}", string.Join(", ", recipientList), subject);
            throw;
        }
    }

    private static bool IsMailAddress(string? value, out string address)
    {
        address = string.Empty;
        if (string.IsNullOrWhiteSpace(value))
            return false;

        // MimeKit accepts addresses without a domain by default, so require the '@' explicitly.
        if (!MailboxAddress.TryParse(new ParserOptions { AllowAddressesWithoutDomain = false }, value.Trim(), out var mailbox)
            || !mailbox.Address.Contains('@'))
            return false;

        address = value.Trim();
        return true;
    }

    private static MimeMessage BuildMimeMessage(SmtpSettings settings, string subject, string htmlBody, List<string> recipients)
    {
        var message = new MimeMessage();

        var sender = new MailboxAddress(settings.FromName, settings.FromAddress);
        message.From.Add(sender);
        message.Sender = sender;

        message.To.AddRange(recipients.Select(email => new MailboxAddress(email, email)));
        message.Subject = subject;

        var bodyBuilder = new BodyBuilder
        {
            HtmlBody = htmlBody
        };
        message.Body = bodyBuilder.ToMessageBody();

        return message;
    }

    private async Task SendToSmtpAsync(SmtpSettings settings, MimeMessage message, CancellationToken cancellationToken)
    {
        await smtpClient.ConnectAsync(settings.Host, settings.Port, cancellationToken: cancellationToken);
        await smtpClient.SendAsync(message, cancellationToken);
        await smtpClient.DisconnectAsync(true, cancellationToken);
    }
}
