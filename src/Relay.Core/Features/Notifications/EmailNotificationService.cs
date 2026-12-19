using System.Reflection;
using System.Text.Json;
using Hangfire;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Relay.Core.Common.Extensions;
using Relay.Core.Common.Jobs;
using Relay.Core.Contracts.Email;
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

public class EmailNotificationService(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IEmailService emailService,
    IBackgroundJobClient backgroundJobClient,
    ICurrentDispatchContext dispatchContext,
    IConfiguration config,
    ILogger<EmailNotificationService> logger,
    IOptions<EmailNotificationOptions> options)
    : IEmailNotificationService, IAssignmentEditedNotifier
{
    private readonly EmailNotificationOptions _options = options.Value;
    private readonly Dictionary<string, Template> _templateCache = new();

    private static readonly JsonSerializerOptions OutboxJsonOptions = new(JsonSerializerDefaults.Web);

    private async Task AddInAppNotificationsAsync(
        IEnumerable<Guid> userIds, NotificationType type, string message, int? assignmentId)
    {
        var recipientIds = userIds.Distinct().ToList();
        if (recipientIds.Count == 0)
            return;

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

        var title = PushTitleFor(type);
        Dictionary<string, string>? data = assignmentId is { } id
            ? new Dictionary<string, string> { ["assignmentId"] = id.ToString() }
            : null;

        var newlyNotified = await unitOfWork.NotificationRepository.TryAddForDispatchAsync(
            dispatchKey,
            notifications,
            recipients => (
                PushDispatchMessage.MessageType,
                JsonSerializer.Serialize(new PushDispatchMessage(recipients, title, message, data), OutboxJsonOptions)));

        if (dispatchKey is not null && newlyNotified.Count == 0)
        {
            logger.LogInformation(
                "Skipping duplicate notification dispatch {DispatchKey} ({NotificationType}, assignment {AssignmentId}) — job/outbox retry",
                dispatchKey, type, assignmentId);
        }
    }

    private static string PushTitleFor(NotificationType type) => type switch
    {
        NotificationType.AssignmentCreated => "New assignment",
        NotificationType.CommentAdded => "New comment",
        NotificationType.AttachmentAdded => "New attachment",
        NotificationType.AssignmentEdited => "Assignment updated",
        NotificationType.PersonAdded => "Added to an assignment",
        NotificationType.PersonRemoved => "Removed from an assignment",
        NotificationType.AssignmentCompleted => "Assignment completed",
        NotificationType.AssignmentDue => "Assignment due soon",
        NotificationType.AssignmentInReview => "Awaiting your review",
        NotificationType.AssignmentShared => "Assignment shared with your department",
        NotificationType.AssignmentUnshared => "Assignment no longer shared",
        _ => AppInfo.Name,
    };

    public async Task NotifyAsync(
        AssignmentEditedNotification n,
        CancellationToken cancellationToken = default)
    {
        var assignment = await unitOfWork.AssignmentRepository
            .GetByIdWithIncludesAsync(n.AssignmentId);

        await SendMainEditNotification(assignment, n.ActorGuid, cancellationToken);

        foreach (var added in n.AddedPeople)
            await SendPersonAddedNotification(
                assignment, added.PersonGuid, added.Relationship, cancellationToken);

        foreach (var removed in n.RemovedPeople)
            await SendPersonRemovedNotification(
                assignment, removed.PersonGuid, removed.Relationship, cancellationToken);

        if (n.Completed)
            await SendCompletionNotifications(assignment, n.ActorGuid, cancellationToken);
    }

    public async Task NotifyAssignmentCreatedAsync(int assignmentId, CancellationToken cancellationToken = default)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);

            var recipients = new HashSet<string>();
            var recipientGuids = new HashSet<Guid>();

            var solvers = await MapPeopleBo(assignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Solver).ToList());
            recipients.UnionWith(solvers.Select(s => s.Email));

            var coworkers = await MapPeopleBo(assignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Coworker).ToList());
            recipients.UnionWith(coworkers.Select(c => c.Email));

            var informed = await MapPeopleBo(assignment.AssignmentPeople.Where(x => x.Relationship == Relationship.Informed).ToList());
            recipients.UnionWith(informed.Select(i => i.Email));

            recipientGuids.UnionWith(assignment.AssignmentPeople
                .Where(x => x.Relationship is Relationship.Solver or Relationship.Coworker or Relationship.Informed)
                .Select(x => x.PersonGuid));

            var responsiblePerson = await MapPersonBo(assignment.ResponsibleGuid);
            recipients.Add(responsiblePerson.Email);
            recipientGuids.Add(assignment.ResponsibleGuid);

            var creator = await MapPersonBo(assignment.CreatedByGuid);
            recipients.Add(creator.Email);
            recipientGuids.Add(assignment.CreatedByGuid);

            if (assignment.Level <= _options.AdminInformedUpToLevel)
            {
                var admins = assignment.AssignmentDepartments.Select(x => x.Department).SelectMany(x => x.Admins).ToList();
                var adminPeople = await Task.WhenAll(admins.Select(a => MapPersonBo(a.GUID)));
                recipients.UnionWith(adminPeople.Select(a => a.Email));
                recipientGuids.UnionWith(admins.Select(a => a.GUID));
            }

            var emailData = await BuildAssignmentCreatedEmailDataAsync(assignment, solvers, coworkers, informed);

            var htmlBody = await RenderTemplateAsync("AssignmentCreated", emailData);

            var subject = assignment.ParentId == null
                ? $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Top-level assignment created"
                : $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Assignment created";

            await AddInAppNotificationsAsync(recipientGuids, NotificationType.AssignmentCreated, subject, assignment.Id);

            var recipientList = recipients.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
            if (recipientList.Any())
            {
                backgroundJobClient.Enqueue(() =>
                    emailService.SendEmailAsync(subject, htmlBody, recipientList, cancellationToken));

                logger.LogInformation(
                    "Enqueued AssignmentCreated notification for assignment {AssignmentId} to {RecipientCount} recipients",
                    assignmentId, recipientList.Count);
            }
            else
            {
                logger.LogWarning("No valid recipients found for assignment {AssignmentId}", assignmentId);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send AssignmentCreated notification for assignment {AssignmentId}", assignmentId);
            throw;
        }
    }

    private async Task<AssignmentCreatedEmailData> BuildAssignmentCreatedEmailDataAsync(
        Assignment assignment,
        List<PersonDto> solvers,
        List<PersonDto> coworkers,
        List<PersonDto> informed)
    {
        var author = await MapPersonBo(assignment.CreatedByGuid);
        var detailUri = BuildDetailUri(assignment.Id);

        var responsiblePerson = await MapPersonBo(assignment.ResponsibleGuid);
        var managerOwnerString = responsiblePerson.DisplayName;

        var departmentCodes = assignment.AssignmentDepartments.Select(x => x.Department.Code).ToList();
        var departmentText = GetDepartmentText(departmentCodes);

        return new AssignmentCreatedEmailData
        {
            ParentId = assignment.ParentId,
            Year = assignment.Year,
            AuthorName = author.DisplayName,
            AssignmentUri = detailUri,
            AssignmentCode = assignment.Code.SeparateCodeForView(),
            AssignmentName = assignment.Name,
            Description = assignment.Description,
            ManagerOwnerString = managerOwnerString,
            SolverNames = solvers.Select(s => s.DisplayName).ToList(),
            CoworkerNames = coworkers.Select(c => c.DisplayName).ToList(),
            InformedNames = informed.Select(i => i.DisplayName).ToList(),
            DepartmentCodes = departmentCodes,
            DepartmentText = departmentText
        };
    }

    private string BuildDetailUri(int assignmentId)
    {
        return $"https://{_options.BaseUrl}/assignments/{assignmentId}";
    }

    private string GetDepartmentText(List<int> departmentCodes)
    {
        if (departmentCodes.Count == 1)
            return $"department {departmentCodes.First()}";

        return $"departments {string.Join(", ", departmentCodes)}";
    }

    private async Task<PersonDto> MapPersonBo(Guid guid)
    {
        var person = await directory.GetPersonAsync(guid);
        return personsMapper.ToPersonDto(person);
    }

    private async Task<List<PersonDto>> MapPeopleBo(
        List<AssignmentPerson> assignmentPeople)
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

            var context = new TemplateContext { MemberRenamer = StandardMemberRenamer.Rename };
            context.PushGlobal(scriptObject);

            var result = await template.RenderAsync(context);
            return result;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to render template {TemplateName}", templateName);
            throw;
        }
    }

    private async Task<string> LoadTemplateContentAsync(string templateName)
    {
        var assembly = Assembly.GetExecutingAssembly();
        var resourceName = $"{assembly.GetName().Name}.Features.Notifications.Templates.{templateName}.sbn";

        await using var stream = assembly.GetManifestResourceStream(resourceName)
                                 ?? throw new FileNotFoundException($"Template not found: {resourceName}");

        using var reader = new StreamReader(stream);
        return await reader.ReadToEndAsync();
    }

    private static string ToSnakeCase(string input)
    {
        if (string.IsNullOrEmpty(input))
            return input;

        var result = new System.Text.StringBuilder();
        result.Append(char.ToLowerInvariant(input[0]));

        for (int i = 1; i < input.Length; i++)
        {
            if (char.IsUpper(input[i]))
            {
                result.Append('_');
                result.Append(char.ToLowerInvariant(input[i]));
            }
            else
            {
                result.Append(input[i]);
            }
        }

        return result.ToString();
    }

    private async Task SendMainEditNotification(
        Assignment assignment, Guid actorGuid, CancellationToken cancellationToken)
    {
        var actor = await MapPersonBo(actorGuid);
        var emailData = BuildMinimalEditEmailData(assignment, actor.DisplayName);

        var recipients = new HashSet<string>();
        var currentPeople = await Task.WhenAll(
            assignment.AssignmentPeople.Select(ap => MapPersonBo(ap.PersonGuid)));

        foreach (var person in currentPeople)
        {
            if (!Guid.TryParse(person.Guid, out var personGuid) || personGuid != actorGuid)
                recipients.Add(person.Email);
        }

        if (!recipients.Any())
            return;

        var htmlBody = await RenderTemplateAsync("AssignmentEditInfo", emailData);
        var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Updated";

        var recipientGuids = assignment.AssignmentPeople
            .Select(ap => ap.PersonGuid)
            .Where(guid => guid != actorGuid);
        await AddInAppNotificationsAsync(recipientGuids, NotificationType.AssignmentEdited, subject, assignment.Id);

        var recipientList = recipients.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
        backgroundJobClient.Enqueue(() =>
            emailService.SendEmailAsync(subject, htmlBody, recipientList, cancellationToken));
    }

    private async Task SendPersonAddedNotification(
        Assignment assignment, Guid personGuid, Relationship relationship, CancellationToken cancellationToken)
    {
        var emailData = BuildMinimalEditEmailData(assignment, string.Empty);
        emailData.RelationshipType = MapRelationshipType(assignment, relationship);

        var htmlBody = await RenderTemplateAsync("PersonAddedToAssignment", emailData);
        var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Added to the assignment";

        await AddInAppNotificationsAsync([personGuid], NotificationType.PersonAdded, subject, assignment.Id);

        var person = await MapPersonBo(personGuid);
        if (!string.IsNullOrWhiteSpace(person.Email))
        {
            var mailList = new List<string> { person.Email };
            backgroundJobClient.Enqueue(() =>
                emailService.SendEmailAsync(subject, htmlBody, mailList, cancellationToken));
        }
    }

    private async Task SendPersonRemovedNotification(
        Assignment assignment, Guid personGuid, Relationship relationship, CancellationToken cancellationToken)
    {
        var emailData = BuildMinimalEditEmailData(assignment, string.Empty);
        emailData.RelationshipType = MapRelationshipType(assignment, relationship);

        var htmlBody = await RenderTemplateAsync("PersonRemovedFromAssignment", emailData);
        var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Removed from the assignment";

        await AddInAppNotificationsAsync([personGuid], NotificationType.PersonRemoved, subject, assignment.Id);

        var person = await MapPersonBo(personGuid);
        if (!string.IsNullOrWhiteSpace(person.Email))
        {
            var mailList = new List<string> { person.Email };
            backgroundJobClient.Enqueue(() =>
                emailService.SendEmailAsync(subject, htmlBody, mailList, cancellationToken));
        }
    }

    private async Task SendCompletionNotifications(
        Assignment assignment, Guid actorGuid, CancellationToken cancellationToken)
    {
        var actor = await MapPersonBo(actorGuid);
        var emailData = BuildMinimalEditEmailData(assignment, actor.DisplayName);

        var recipients = new HashSet<string>();
        var allPeople = await Task.WhenAll(
            assignment.AssignmentPeople.Select(ap => MapPersonBo(ap.PersonGuid)));
        recipients.UnionWith(allPeople.Select(p => p.Email));
        recipients.Add(actor.Email);

        var htmlBody = await RenderTemplateAsync("AssignmentCompleted", emailData);
        var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Completed";

        var recipientGuids = assignment.AssignmentPeople.Select(ap => ap.PersonGuid).Append(actorGuid);
        await AddInAppNotificationsAsync(recipientGuids, NotificationType.AssignmentCompleted, subject, assignment.Id);

        var recipientList = recipients.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
        if (recipientList.Any())
        {
            backgroundJobClient.Enqueue(() =>
                emailService.SendEmailAsync(subject, htmlBody, recipientList, cancellationToken));
        }

        if (assignment.ParentId != null)
        {
            var parent = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync((int)assignment.ParentId);
            emailData.Parent = new ParentAssignmentInfo
            {
                Year = parent.Year,
                AssignmentCode = parent.Code.SeparateCodeForView(),
                AssignmentName = parent.Name,
                AssignmentUri = BuildDetailUri(parent.Id)
            };

            var parentPeople = await Task.WhenAll(
                parent.AssignmentPeople.Select(ap => MapPersonBo(ap.PersonGuid)));
            var parentRecipients = parentPeople.Select(p => p.Email)
                .Where(r => !string.IsNullOrWhiteSpace(r))
                .Distinct()
                .ToList();

            var parentSubject = $"{AppInfo.Name}: {parent.Code.SeparateCodeForView()} - Sub-assignment completed";
            var parentGuids = parent.AssignmentPeople.Select(ap => ap.PersonGuid);
            await AddInAppNotificationsAsync(parentGuids, NotificationType.AssignmentCompleted, parentSubject, parent.Id);

            if (parentRecipients.Any())
            {
                var parentHtmlBody = await RenderTemplateAsync("AssignmentChildCompleted", emailData);
                backgroundJobClient.Enqueue(() =>
                    emailService.SendEmailAsync(parentSubject, parentHtmlBody, parentRecipients, cancellationToken));
            }
        }
    }

    private AssignmentEditedEmailData BuildMinimalEditEmailData(Assignment assignment, string authorName) =>
        new()
        {
            Year = assignment.Year,
            AssignmentUri = BuildDetailUri(assignment.Id),
            AssignmentCode = assignment.Code.SeparateCodeForView(),
            AssignmentName = assignment.Name,
            AuthorName = authorName,
            Note = string.Empty,
            PropertyChanges = [],
        };

    private static string MapRelationshipType(Assignment assignment, Relationship relationship) =>
        relationship switch
        {
            Relationship.Solver => assignment.ParentId == null ? "responsible" : "solver",
            Relationship.Coworker => "coworker",
            Relationship.Informed => "informed",
            _ => "none",
        };

    public async Task NotifyAssignmentsDueAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var daysBefore = config.GetDaysBeforeDueNotificationSettings();
            if (daysBefore == null)
            {
                logger.LogError("Failed retrieving DaysBeforeDue from configuration");
                return;
            }

            await foreach (var assignment in unitOfWork.AssignmentRepository.GetDueAssignmentsAsync(daysBefore).WithCancellation(cancellationToken))
            {
                await NotifySingleAssignmentDueAsync(assignment, cancellationToken);
            }

            logger.LogInformation("Completed NotifyAssignmentsDue job");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send due date notifications");
            throw;
        }
    }

    private async Task NotifySingleAssignmentDueAsync(
        Assignment assignment,
        CancellationToken cancellationToken)
    {
        var daysBeforeDue = Math.Abs((DateTime.Today - assignment.DateOfExpectedCompletion).Days);
        var emailData = new AssignmentDueEmailData
        {
            AssignmentUri = BuildDetailUri(assignment.Id),
            DayBeforeDue = daysBeforeDue,
            Name = assignment.Name,
            Code = assignment.Code.SeparateCodeForView(),
            DateOfExpectedCompletion = assignment.DateOfExpectedCompletion.ToCustomFormat()
        };

        var recipients = new List<string>();
        var allPeople = await Task.WhenAll(
            assignment.AssignmentPeople.Select(ap => MapPersonBo(ap.PersonGuid)));
        recipients.AddRange(allPeople.Select(p => p.Email));

        if (!recipients.Any())
            return;

        var htmlBody = await RenderTemplateAsync("AssignmentDueDate", emailData);

        var subject = $"{AppInfo.Name}: deadline approaching";
        var message = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Deadline approaching";

        var recipientGuids = assignment.AssignmentPeople.Select(ap => ap.PersonGuid);
        await AddInAppNotificationsAsync(recipientGuids, NotificationType.AssignmentDue, message, assignment.Id);

        var recipientList = recipients.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
        if (recipientList.Any())
        {
            backgroundJobClient.Enqueue(() =>
                emailService.SendEmailAsync(subject, htmlBody, recipientList, cancellationToken));
        }
    }

    public async Task NotifyAttachmentAddedAsync(int assignmentId, string fileName, CancellationToken cancellationToken = default)
    {
        try
        {
            var attachment = await unitOfWork.AttachmentsRepository
                .GetByAssignmentAndNameAsync(assignmentId, fileName, cancellationToken);
            if (attachment is null)
            {
                logger.LogInformation(
                    "Skipping AttachmentAdded notification — attachment '{FileName}' on assignment {AssignmentId} no longer exists",
                    fileName, assignmentId);
                return;
            }

            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(attachment.AssignmentId);

            var author = await MapPersonBo(attachment.AuthorGuid);
            var emailData = new AttachmentAddedEmailData
            {
                Year = assignment.Year,
                AssignmentCode = assignment.Code.SeparateCodeForView(),
                AssignmentName = assignment.Name,
                AssignmentUri = BuildDetailUri(assignment.Id),
                AttachmentName = attachment.Name,
                AuthorName = author.DisplayName,
                DateInserted = attachment.DateInserted.ToCustomFormat()
            };

            var recipients = FilterRecipientsByFlag(
                assignment.AssignmentPeople,
                assignment.NotificationSettings,
                NotificationSettingFlags.NewAttachments);

            recipients = recipients.Where(x => x.PersonGuid != attachment.AuthorGuid).ToList();

            if (recipients.Count == 0)
                return;

            var peopleBo = await Task.WhenAll(recipients.Select(x => MapPersonBo(x.Person.GUID)));
            var recipientEmails = peopleBo
                .Select(x => x.Email)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (!recipientEmails.Any())
                return;

            var htmlBody = await RenderTemplateAsync("AttachmentAdded", emailData);

            var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - New attachment";

            await AddInAppNotificationsAsync(
                recipients.Select(x => x.PersonGuid), NotificationType.AttachmentAdded, subject, assignment.Id);

            backgroundJobClient.Enqueue(() =>
                emailService.SendEmailAsync(subject, htmlBody, recipientEmails, cancellationToken));

            logger.LogInformation(
                "Enqueued AttachmentAdded notification for attachment {AttachmentId} on assignment {AssignmentId}",
                attachment.Id, assignment.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to send AttachmentAdded notification for attachment '{FileName}' on assignment {AssignmentId}",
                fileName, assignmentId);
            throw;
        }
    }

    public async Task NotifyCommentAddedAsync(int commentId, CancellationToken cancellationToken = default)
    {
        try
        {
            var comment = await unitOfWork.CommentsRepository.GetByIdWithAssignmentAsync(commentId);
            var assignment = comment.Assignment;

            var author = await MapPersonBo(comment.AuthorGuid);
            var emailData = new CommentAddedEmailData
            {
                Year = assignment.Year,
                AssignmentCode = assignment.Code.SeparateCodeForView(),
                AssignmentName = assignment.Name,
                AssignmentUri = BuildDetailUri(assignment.Id),
                AuthorName = author.DisplayName,
                CommentText = comment.Text,
                DateCreated = comment.DateCreated.ToCustomFormat()
            };

            var recipients = FilterRecipientsByFlag(
                assignment.AssignmentPeople,
                assignment.NotificationSettings,
                NotificationSettingFlags.OnComments);

            recipients = recipients.Where(x => x.PersonGuid != comment.AuthorGuid).ToList();

            if (recipients.Count == 0)
                return;

            var peopleBo = await Task.WhenAll(recipients.Select(x => MapPersonBo(x.Person.GUID)));
            var recipientEmails = peopleBo
                .Select(x => x.Email)
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Distinct()
                .ToList();

            if (recipientEmails.Count == 0)
                return;

            var htmlBody = await RenderTemplateAsync("CommentAdded", emailData);

            var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - New comment";

            await AddInAppNotificationsAsync(
                recipients.Select(x => x.PersonGuid), NotificationType.CommentAdded, subject, assignment.Id);

            backgroundJobClient.Enqueue(() =>
                emailService.SendEmailAsync(subject, htmlBody, recipientEmails, cancellationToken));

            logger.LogInformation(
                "Enqueued CommentAdded notification for comment {CommentId} on assignment {AssignmentId}",
                commentId, assignment.Id);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send CommentAdded notification for comment {CommentId}", commentId);
            throw;
        }
    }

    public async Task NotifyReviewSubmittedAsync(int assignmentId, Guid actorGuid, CancellationToken cancellationToken = default)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);
            var actor = await MapPersonBo(actorGuid);

            var recipientGuids = new HashSet<Guid> { assignment.CreatedByGuid };
            var recipientEmails = new HashSet<string>();

            var creator = await MapPersonBo(assignment.CreatedByGuid);
            if (!string.IsNullOrWhiteSpace(creator.Email))
                recipientEmails.Add(creator.Email);

            var ownerPerson = await MapPersonBo(assignment.ResponsibleGuid);
            recipientGuids.Add(assignment.ResponsibleGuid);
            if (!string.IsNullOrWhiteSpace(ownerPerson.Email))
                recipientEmails.Add(ownerPerson.Email);

            recipientGuids.Remove(actorGuid);

            var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Submitted for review";
            await AddInAppNotificationsAsync(recipientGuids, NotificationType.AssignmentInReview, subject, assignment.Id);

            var emailData = BuildMinimalEditEmailData(assignment, actor.DisplayName);
            var htmlBody = await RenderTemplateAsync("AssignmentInReview", emailData);
            var mailList = recipientEmails.Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
            if (mailList.Count > 0)
                backgroundJobClient.Enqueue(() => emailService.SendEmailAsync(subject, htmlBody, mailList, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send ReviewSubmitted notification for assignment {AssignmentId}", assignmentId);
            throw;
        }
    }

    public async Task NotifyReviewRejectedAsync(int assignmentId, Guid actorGuid, CancellationToken cancellationToken = default)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);
            var actor = await MapPersonBo(actorGuid);

            var solverGuids = assignment.AssignmentPeople
                .Where(x => x.Relationship == Relationship.Solver && x.PersonGuid != actorGuid)
                .Select(x => x.PersonGuid)
                .ToList();

            if (solverGuids.Count == 0)
                return;

            var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - Returned for rework";
            await AddInAppNotificationsAsync(solverGuids, NotificationType.AssignmentEdited, subject, assignment.Id);

            var solvers = await Task.WhenAll(solverGuids.Select(MapPersonBo));
            var mailList = solvers.Select(s => s.Email).Where(r => !string.IsNullOrWhiteSpace(r)).Distinct().ToList();
            if (mailList.Count == 0)
                return;

            var emailData = BuildMinimalEditEmailData(assignment, actor.DisplayName);
            var htmlBody = await RenderTemplateAsync("AssignmentReviewRejected", emailData);
            backgroundJobClient.Enqueue(() => emailService.SendEmailAsync(subject, htmlBody, mailList, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send ReviewRejected notification for assignment {AssignmentId}", assignmentId);
            throw;
        }
    }

    public Task NotifyAssignmentSharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default)
        => NotifyDepartmentSharingChangeAsync(assignmentId, departmentId, isShare: true, cancellationToken);

    public Task NotifyAssignmentUnsharedAsync(int assignmentId, int departmentId, CancellationToken cancellationToken = default)
        => NotifyDepartmentSharingChangeAsync(assignmentId, departmentId, isShare: false, cancellationToken);

    private async Task NotifyDepartmentSharingChangeAsync(int assignmentId, int departmentId, bool isShare, CancellationToken cancellationToken)
    {
        try
        {
            var assignment = await unitOfWork.AssignmentRepository.GetByIdWithIncludesAsync(assignmentId);
            var department = await unitOfWork.DepartmentRepository.GetByIdAsync(departmentId);

            var adminGuids = department.Admins
                .Select(a => a.GUID)
                .Where(g => g != Guid.Empty)
                .Distinct()
                .ToList();
            if (adminGuids.Count == 0)
                return;

            var (notificationType, templateName, subjectSuffix) = isShare
                ? (NotificationType.AssignmentShared, "AssignmentShared", $"Shared with {department.DepartmentName}")
                : (NotificationType.AssignmentUnshared, "AssignmentUnshared", $"No longer shared with {department.DepartmentName}");

            var subject = $"{AppInfo.Name}: {assignment.Code.SeparateCodeForView()} - {subjectSuffix}";

            await AddInAppNotificationsAsync(adminGuids, notificationType, subject, assignment.Id);

            var admins = await Task.WhenAll(adminGuids.Select(MapPersonBo));
            var mailList = admins
                .Select(a => a.Email)
                .Where(m => !string.IsNullOrWhiteSpace(m))
                .Distinct()
                .ToList();
            if (mailList.Count == 0)
                return;

            var emailData = new AssignmentSharingEmailData
            {
                Year = assignment.Year,
                AssignmentUri = BuildDetailUri(assignment.Id),
                AssignmentCode = assignment.Code.SeparateCodeForView(),
                AssignmentName = assignment.Name,
                DepartmentName = department.DepartmentName,
            };
            var htmlBody = await RenderTemplateAsync(templateName, emailData);
            backgroundJobClient.Enqueue(() => emailService.SendEmailAsync(subject, htmlBody, mailList, cancellationToken));
        }
        catch (Exception ex)
        {
            logger.LogError(ex,
                "Failed to send Assignment{Action} notification for assignment {AssignmentId}, department {DepartmentId}",
                isShare ? "Shared" : "Unshared", assignmentId, departmentId);
            throw;
        }
    }

    private List<AssignmentPerson> FilterRecipientsByFlag(
        IEnumerable<AssignmentPerson> assignmentPeople,
        IEnumerable<TaskUserNotification> notificationSettings,
        NotificationSettingFlags flag)
    {
        var settingsMap = notificationSettings.ToDictionary(x => x.UserId, x => x.Settings);

        return assignmentPeople
            .Where(ap =>
            {
                if (settingsMap.TryGetValue(ap.PersonGuid, out var settings))
                    return settings.HasFlag(flag);

                return true;
            })
            .ToList();
    }
}
