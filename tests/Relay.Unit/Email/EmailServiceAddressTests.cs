using System.Reflection;
using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using NSubstitute;
using Shouldly;
using Relay.Infra.Email;
using Relay.Infra.Email.Configuration;

namespace Relay.Unit.Email;

public sealed class EmailServiceAddressTests
{
    private static SmtpSettings Settings(RecipientFilterMode mode, params string[] allowList) => new()
    {
        Enabled = true,
        Host = "smtp.test",
        Port = 25,
        FromAddress = "relay@example.com",
        FromName = "TT",
        RecipientFilter = mode,
        RecipientAllowList = [.. allowList],
    };

    private static EmailService Create(ISmtpClient smtp, SmtpSettings settings) =>
        new(NullLogger<EmailService>.Instance, smtp, Options.Create(settings));

    [Fact]
    public async Task SendEmail_DropsPlaceholderJunkAndDuplicates()
    {
        var smtp = Substitute.For<ISmtpClient>();
        var sut = Create(smtp, Settings(RecipientFilterMode.Off));

        await sut.SendEmailAsync("Subject", "<p>x</p>",
            ["avery@example.com", "Not Found", "", "  ", "bob", "Avery@EXAMPLE.com", "jordan@example.com"]);

        await smtp.Received(1).SendAsync(
            Arg.Is<MimeMessage>(m => m.To.Mailboxes.Select(a => a.Address).SequenceEqual(new[] { "avery@example.com", "jordan@example.com" })),
            Arg.Any<CancellationToken>(), Arg.Any<MailKit.ITransferProgress>());
    }

    [Fact]
    public async Task SendEmail_OnlyPlaceholder_NeverSends()
    {
        var smtp = Substitute.For<ISmtpClient>();
        var sut = Create(smtp, Settings(RecipientFilterMode.Off));

        await sut.SendEmailAsync("Subject", "<p>x</p>", ["Not Found"]);

        smtp.ReceivedCalls().ShouldBeEmpty();
    }

    [Fact]
    public async Task SendEmail_AllowListOn_PlaceholderDoesNotReachTheMessage()
    {
        var smtp = Substitute.For<ISmtpClient>();
        var sut = Create(smtp, Settings(RecipientFilterMode.AllowList, "ok@example.com", "Not Found"));

        await sut.SendEmailAsync("Subject", "<p>x</p>", ["ok@example.com", "Not Found"]);

        await smtp.Received(1).SendAsync(
            Arg.Is<MimeMessage>(m => m.To.Mailboxes.Select(a => a.Address).SequenceEqual(new[] { "ok@example.com" })),
            Arg.Any<CancellationToken>(), Arg.Any<MailKit.ITransferProgress>());
    }

    [Fact]
    public void TolerantSmtpClient_RefusedRecipient_DoesNotThrow()
    {
        using var client = new TolerantSmtpClient(NullLogger<TolerantSmtpClient>.Instance);
        var method = typeof(TolerantSmtpClient).GetMethod(
            "OnRecipientNotAccepted", BindingFlags.Instance | BindingFlags.NonPublic)!;

        Should.NotThrow(() => method.Invoke(client,
            [new MimeMessage(), new MailboxAddress("x", "gone@example.com"), new SmtpResponse(SmtpStatusCode.MailboxUnavailable, "550 no such user")]));
    }
}
