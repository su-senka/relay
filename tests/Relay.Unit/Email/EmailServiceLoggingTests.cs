using MailKit.Net.Smtp;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MimeKit;
using NSubstitute;
using NSubstitute.ExceptionExtensions;
using Shouldly;
using Relay.Infra.Email;
using Relay.Infra.Email.Configuration;

namespace Relay.Unit.Email;

/// <summary>Recipients are personal data: the logs say how many, never who.</summary>
public sealed class EmailServiceLoggingTests
{
    private const string Kept = "kept@example.com";
    private const string Filtered = "filtered@example.com";
    private const string Junk = "Not Found";

    private static SmtpSettings Settings(RecipientFilterMode mode, params string[] allowList) => new()
    {
        Enabled = true,
        Host = "smtp.test",
        Port = 25,
        FromAddress = "relay@example.com",
        FromName = "Relay",
        RecipientFilter = mode,
        RecipientAllowList = [.. allowList],
    };

    [Fact]
    public async Task Dropped_and_filtered_recipients_are_counted_not_named()
    {
        var log = new CapturingLogger();
        var sut = new EmailService(log, Substitute.For<ISmtpClient>(), Options.Create(Settings(RecipientFilterMode.AllowList, Kept)));

        await sut.SendEmailAsync("Subject", "<p>x</p>", [Kept, Filtered, Junk]);

        log.Messages.ShouldContain(m => m.Contains("Dropped 1 recipient(s)"));
        log.Messages.ShouldContain(m => m.Contains("dropped 1 of 2 recipient(s)"));
        log.Messages.ShouldAllBe(m => !m.Contains(Filtered) && !m.Contains(Junk) && !m.Contains(Kept));
    }

    [Fact]
    public async Task A_failed_send_is_counted_not_named()
    {
        var log = new CapturingLogger();
        var smtp = Substitute.For<ISmtpClient>();
        smtp.ConnectAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<MailKit.Security.SecureSocketOptions>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new SmtpProtocolException("down"));
        var sut = new EmailService(log, smtp, Options.Create(Settings(RecipientFilterMode.Off)));

        await Should.ThrowAsync<Exception>(() => sut.SendEmailAsync("Subject", "<p>x</p>", [Kept]));

        log.Messages.ShouldContain(m => m.Contains("Failed to send email to 1 recipient(s)"));
        log.Messages.ShouldAllBe(m => !m.Contains(Kept));
    }

    private sealed class CapturingLogger : ILogger<EmailService>
    {
        public List<string> Messages { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            => Messages.Add(formatter(state, exception));
    }
}
