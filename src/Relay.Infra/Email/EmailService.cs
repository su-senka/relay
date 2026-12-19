using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using Relay.Core.Contracts.Email;
using Relay.Infra.Email.Configuration;

namespace Relay.Infra.Email;

public class EmailService(ILogger<EmailService> logger, ISmtpClient smtpClient, IOptions<SmtpSettings> smtpOptions) : IEmailService
{
    private readonly SmtpSettings _smtpSettings = smtpOptions.Value;

    public async Task SendEmailAsync(
        string subject,
        string htmlBody,
        IEnumerable<string> recipients,
        CancellationToken cancellationToken = default)
    {
        if (!_smtpSettings.Enabled)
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

        try
        {
            var message = BuildMimeMessage(subject, htmlBody, recipientList);
            await SendToSmtpAsync(message, cancellationToken);
            logger.LogInformation("Email sent successfully to {Count} recipient(s): {Subject}", recipientList.Count, subject);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send email to {Recipients}. Subject: {Subject}", string.Join(", ", recipientList), subject);
            throw;
        }
    }

    private MimeMessage BuildMimeMessage(string subject, string htmlBody, List<string> recipients)
    {
        var message = new MimeMessage();

        var sender = new MailboxAddress(_smtpSettings.FromName, _smtpSettings.FromAddress);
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

    private async Task SendToSmtpAsync(MimeMessage message, CancellationToken cancellationToken)
    {
        await smtpClient.ConnectAsync(_smtpSettings.Host, _smtpSettings.Port, cancellationToken: cancellationToken);
        await smtpClient.SendAsync(message, cancellationToken);
        await smtpClient.DisconnectAsync(true, cancellationToken);
    }
}
