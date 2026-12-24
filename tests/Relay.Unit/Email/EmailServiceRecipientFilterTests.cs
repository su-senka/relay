using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MimeKit;
using NSubstitute;
using Shouldly;
using Relay.Infra.Email;
using Relay.Infra.Email.Configuration;

namespace Relay.Unit.Email;

public sealed class EmailServiceRecipientFilterTests
{
    private static SmtpSettings Settings(RecipientFilterMode? mode = null, params string[] allowList) => new()
    {
        Enabled = true,
        Host = "smtp.test",
        Port = 25,
        FromAddress = "relay@example.com",
        FromName = "TT",
        RecipientFilter = mode ?? RecipientFilterMode.AllowList,
        RecipientAllowList = [.. allowList],
    };

    [Fact]
    public void Filter_DefaultsToAllowList_AndEmptyListSendsToNobody()
    {
        new SmtpSettings().RecipientFilter.ShouldBe(RecipientFilterMode.AllowList);
        new SmtpSettings().FilterRecipients(["a@example.com"]).ShouldBeEmpty();
    }

    [Fact]
    public void Filter_KeepsListedAddresses_IgnoringCaseAndWhitespace()
    {
        var settings = Settings(null, " Sam.Carter@example.com ");

        settings.FilterRecipients(["sam.carter@EXAMPLE.com", "other@example.com"]).ShouldBe(["sam.carter@EXAMPLE.com"]);
    }

    [Fact]
    public void Filter_DomainEntry_MatchesWholeDomainOnly()
    {
        var settings = Settings(null, "@example.com");

        settings.FilterRecipients(["a@example.com", "b@evil-example.com", "c@example.com.evil.test", "d@other.test"])
            .ShouldBe(["a@example.com"]);
    }

    [Fact]
    public void Filter_Off_LetsEveryoneThrough()
    {
        Settings(RecipientFilterMode.Off).FilterRecipients(["a@x.cz", "b@y.cz"]).ShouldBe(["a@x.cz", "b@y.cz"]);
    }

    [Fact]
    public async Task SendEmail_SendsOnlyToAllowedRecipients()
    {
        var smtp = Substitute.For<ISmtpClient>();
        var sut = Create(smtp, Settings(null, "ok@example.com"));

        await sut.SendEmailAsync("Subject", "<p>x</p>", ["ok@example.com", "blocked@other.test"]);

        await smtp.Received(1).SendAsync(
            Arg.Is<MailKit.ISendRequest>(r => r is TolerantSendRequest && r.Message.To.Mailboxes.Select(a => a.Address).SequenceEqual(new[] { "ok@example.com" })),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SendEmail_NobodyAllowed_DoesNotEvenConnect()
    {
        var smtp = Substitute.For<ISmtpClient>();
        var sut = Create(smtp, Settings(null, "ok@example.com"));

        await sut.SendEmailAsync("Subject", "<p>x</p>", ["blocked@other.test"]);

        smtp.ReceivedCalls().ShouldBeEmpty();
    }

    private static EmailService Create(ISmtpClient smtp, SmtpSettings settings) =>
        new(NullLogger<EmailService>.Instance, smtp, Options.Create(settings));
}
