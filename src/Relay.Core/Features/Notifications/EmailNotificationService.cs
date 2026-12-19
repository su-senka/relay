using Relay.Core.Common.Calendar;
using System.Reflection;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Relay.Core.Common.Extensions;
using Relay.Core.Common.Jobs;
using Relay.Core.Contracts.Email;
using Relay.Core.Contracts.Notifications;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Extensions;
using Relay.Core.Features.Notifications.Configuration;
using Relay.Core.Features.Notifications.Models;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Persons.Models;
using Scriban;
using Scriban.Runtime;

namespace Relay.Core.Features.Notifications;

/// <summary>
/// Every notice about a task, in mail and in-app. One file per kind of event (<c>EmailNotificationService.*.cs</c>);
/// this one holds what they share: who gets it (<see cref="Recipients"/>), and one send path that writes the in-app
/// notices and enqueues the mail for the same people (notification audit 2026-12).
/// </summary>
public partial class EmailNotificationService(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IEmailService emailService,
    IBackgroundJobClient backgroundJobClient,
    ICurrentDispatchContext dispatchContext,
    IConfiguration config,
    ILogger<EmailNotificationService> logger,
    IOptions<EmailNotificationOptions> options,
    INotificationSwitchesStore? switches = null,
    TimeProvider? time = null,
    IWorkingCalendar? calendar = null)
    : IEmailNotificationService, IAssignmentEditedNotifier
{
    private readonly EmailNotificationOptions _options = options.Value;
    private const string LayoutName = "_Layout";
    private readonly Dictionary<string, Template> _templateCache = new();

    /// <summary>"TT2026 Task: 1000 26 001 - {what}", the subject and the in-app message of every task notice.</summary>
    private static string Subject(Assignment assignment, string what)
        => $"Relay task {assignment.Code.SeparateCodeForView()} - {what}";

    /// <summary>
    /// One notice to <paramref name="people"/>: the in-app notices and the mail rendered from
    /// <paramref name="template"/>. Nothing for nobody; nothing again for a retried dispatch (DATA-02). The
    /// addresses and the body are ready before the in-app notices are written: a failure on the way leaves
    /// nothing behind, so the retry sends both.
    /// </summary>
    private async Task SendAsync(
        IReadOnlyCollection<Guid> people, NotificationType type, string subject, int assignmentId,
        string template, object model, CancellationToken cancellationToken)
    {
        if (people.Count == 0)
            return;

        var mails = await MailsOfAsync(people);
        var htmlBody = mails.Count > 0 ? await RenderTemplateAsync(template, model) : string.Empty;

        if (await AddInAppNotificationsAsync(people, type, subject, assignmentId) || mails.Count == 0)
            return;

        backgroundJobClient.Enqueue(() => emailService.SendEmailAsync(subject, htmlBody, mails, cancellationToken));
        logger.LogInformation("Enqueued {Template} notification on assignment {AssignmentId} to {RecipientCount} recipients",
            template, assignmentId, mails.Count);
    }

    /// <summary>Their addresses, without blanks and duplicates.</summary>
    private async Task<List<string>> MailsOfAsync(IEnumerable<Guid> people)
    {
        var mails = new List<string>();
        foreach (var guid in people)
        {
            var mail = (await MapPersonBo(guid)).Email;
            if (!string.IsNullOrWhiteSpace(mail) && !mails.Contains(mail))
                mails.Add(mail);
        }

        return mails;
    }

    /// <summary>
    /// Adds the in-app notices. Returns true when this dispatch was already done (every recipient already has
    /// the notice for the dispatch key: a job or outbox retry); callers then do not enqueue the mail again (DATA-02).
    /// </summary>
    private async Task<bool> AddInAppNotificationsAsync(
        IEnumerable<Guid> userIds, NotificationType type, string message, int? assignmentId)
    {
        var recipientIds = userIds.Distinct().ToList();
        if (recipientIds.Count == 0)
            return false;

        var now = DateTime.UtcNow;
        var notifications = recipientIds.Select(userId => new Notification
        {
            UserId = userId,
            Type = type,
            Message = message,
            AssignmentId = assignmentId,
            CreatedAt = now,
        }).ToList();

        var dispatchKey = dispatchContext.DispatchId is { Length: > 0 } dispatchId
            ? $"{dispatchId}:{(int)type}:{assignmentId?.ToString() ?? "-"}"
            : null;

        var newlyNotified = await unitOfWork.NotificationRepository.TryAddForDispatchAsync(dispatchKey, notifications);

        if (dispatchKey is not null && newlyNotified.Count == 0)
        {
            logger.LogInformation(
                "Skipping duplicate notification dispatch {DispatchKey} ({NotificationType}, assignment {AssignmentId}), mail not enqueued again — job/outbox retry",
                dispatchKey, type, assignmentId);
            return true;
        }

        return false;
    }

    private string BuildDetailUri(int assignmentId)
    {
        var url = EmailLinks.AssignmentUrl(_options.BaseUrl, assignmentId);
        if (url.Length == 0)
            logger.LogWarning("Neither EmailNotifications:BaseUrl nor ApplicationAddress is set: mail links will be empty");

        return url;
    }

    private AssignmentEditedEmailData BuildMinimalEditEmailData(Assignment assignment, string authorName, string note = "") =>
        new()
        {
            Year = assignment.Year,
            AssignmentUri = BuildDetailUri(assignment.Id),
            AssignmentCode = assignment.Code.SeparateCodeForView(),
            AssignmentName = assignment.Name,
            AuthorName = authorName,
            Note = note,
            PropertyChanges = [],
        };

    // The address stored from sign-in wins over LDAP; names still come from LDAP. Looked up once per person per
    // service instance. MapPersonBo runs inside Task.WhenAll and the DbContext is not thread-safe, hence the gate.
    private readonly Dictionary<Guid, string?> _storedEmails = new();
    private readonly SemaphoreSlim _storedEmailGate = new(1, 1);

    private async Task<string?> StoredEmailAsync(Guid guid)
    {
        await _storedEmailGate.WaitAsync();
        try
        {
            if (!_storedEmails.TryGetValue(guid, out var email))
            {
                email = await unitOfWork.PeopleRepository.GetEmailAsync(guid);
                _storedEmails[guid] = email;
            }

            return string.IsNullOrWhiteSpace(email) ? null : email;
        }
        finally
        {
            _storedEmailGate.Release();
        }
    }

    private async Task<PersonDto> MapPersonBo(Guid guid)
    {
        var person = await directory.GetPersonAsync(guid);
        var dto = personsMapper.ToPersonDto(person);

        var stored = await StoredEmailAsync(guid);
        if (stored is null)
            return dto;

        return new PersonDto
        {
            DisplayName = dto.DisplayName,
            Guid = dto.Guid,
            Username = dto.Username,
            Email = stored,
        };
    }

    private async Task<List<PersonDto>> MapPeopleBo(List<AssignmentPerson> assignmentPeople)
    {
        var people = await Task.WhenAll(assignmentPeople.Select(ap => MapPersonBo(ap.PersonGuid)));
        return people.ToList();
    }

    private async Task<string> RenderTemplateAsync(string templateName, object model)
    {
        try
        {
            if (!_templateCache.TryGetValue(templateName, out var template))
            {
                var templateContent = await LoadTemplateContentAsync(templateName);
                template = Template.Parse(templateContent);
                _templateCache[templateName] = template;
            }

            var scriptObject = new ScriptObject();
            scriptObject.Import(model, renamer: StandardMemberRenamer.Rename);
            scriptObject.Import("rich", new Func<string?, string>(EmailHtml.Rich));

            var context = new TemplateContext { MemberRenamer = StandardMemberRenamer.Rename };
            context.PushGlobal(scriptObject);

            var body = await template.RenderAsync(context);

            // Every mail goes out in the same frame; the body only supplies its own content.
            scriptObject.SetValue("content", body, true);
            return EmailHtml.Inline(await LayoutTemplate().RenderAsync(context));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to render template {TemplateName}", templateName);
            throw;
        }
    }

    private Template LayoutTemplate()
    {
        if (!_templateCache.TryGetValue(LayoutName, out var layout))
        {
            layout = Template.Parse(LoadTemplateContentAsync(LayoutName).GetAwaiter().GetResult());
            _templateCache[LayoutName] = layout;
        }

        return layout;
    }

    private static async Task<string> LoadTemplateContentAsync(string templateName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"{assembly.GetName().Name}.Features.Notifications.Templates.{templateName}.sbn";

        await using var stream = assembly.GetManifestResourceStream(resourceName)
                                 ?? throw new FileNotFoundException($"Template not found: {resourceName}");

        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }
}
