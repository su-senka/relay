using System.Linq.Expressions;
using Hangfire;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.People;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Notifications;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Core.Features.Mentions;

/// <summary>Where the mention was written: the Mention says "in a comment" or "in the task description".</summary>
public enum MentionSource
{
    Comment,
    Description,
}

/// <summary>
/// Who the current request added as Informed by a mention, by name, for the author's toast. Scoped: the inline-edit controller reads it after the command.
/// </summary>
public sealed class MentionOutcome
{
    public List<string> AddedInformed { get; } = [];
}

/// <summary>
/// `@` mentions on save: who is newly mentioned, adding those not on the task as
/// Informed, and the Mention job.
/// </summary>
public interface IMentionService
{
    /// <summary>
    /// The people mentioned in <paramref name="newHtml"/> and not already in <paramref name="oldHtml"/>
    /// (null for a comment or a new task), without the author. In order of appearance.
    /// </summary>
    IReadOnlyList<Guid> NewMentions(string? oldHtml, string newHtml, Guid author);

    /// <summary>Of <paramref name="mentioned"/>, those not on the task: no role and not its Responsible.</summary>
    IReadOnlyList<Guid> Outsiders(Assignment assignment, IReadOnlyList<Guid> mentioned);

    /// <summary>
    /// Adds <paramref name="outsiders"/> to the tracked task as Informed, marked as by mention, and
    /// records their names in <see cref="MentionOutcome"/>. Their <see cref="Person"/> rows must exist: pass the
    /// mentioned people as <c>people</c> to <c>InlineEditSession.RunAsync</c>. Call before the task is saved.
    /// </summary>
    Task AddAsInformedAsync(Assignment assignment, IReadOnlyList<Guid> outsiders);

    /// <summary>Records names of people added by mention elsewhere (the create form) for the toast.</summary>
    Task RecordAddedAsync(IReadOnlyList<Guid> added);

    /// <summary>The Mention for <paramref name="mentioned"/>, after the save. Nothing for nobody.</summary>
    void EnqueueNotice(int assignmentId, IReadOnlyList<Guid> mentioned, IReadOnlyList<Guid> added, Guid author, MentionSource source);
}

public sealed class MentionService(
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IBackgroundJobClient jobs,
    MentionOutcome outcome) : IMentionService
{
    public IReadOnlyList<Guid> NewMentions(string? oldHtml, string newHtml, Guid author)
    {
        var before = RichRefs.PersonGuids(oldHtml).ToHashSet();
        return RichRefs.PersonGuids(newHtml).Where(g => g != author && !before.Contains(g)).ToList();
    }

    public IReadOnlyList<Guid> Outsiders(Assignment assignment, IReadOnlyList<Guid> mentioned)
        => mentioned
            .Where(g => g != assignment.ResponsibleGuid && assignment.AssignmentPeople.All(p => p.PersonGuid != g))
            .ToList();

    public async Task AddAsInformedAsync(Assignment assignment, IReadOnlyList<Guid> outsiders)
    {
        foreach (var guid in outsiders)
        {
            var name = await NameOfAsync(guid);
            assignment.AssignPerson(guid, Relationship.Informed, name, byMention: true);
            outcome.AddedInformed.Add(name ?? guid.ToString());
        }
    }

    public async Task RecordAddedAsync(IReadOnlyList<Guid> added)
    {
        foreach (var guid in added)
            outcome.AddedInformed.Add(await NameOfAsync(guid) ?? guid.ToString());
    }

    public void EnqueueNotice(int assignmentId, IReadOnlyList<Guid> mentioned, IReadOnlyList<Guid> added, Guid author, MentionSource source)
    {
        if (mentioned.Count == 0)
            return;

        var people = mentioned.ToList();
        var byMention = added.ToList();
        jobs.Enqueue((Expression<Func<IEmailNotificationService, Task>>)(svc =>
            svc.NotifyMentionedAsync(assignmentId, people, byMention, author, source, CancellationToken.None)));
    }

    /// <summary>The name AD gives now, as the history records it; null when AD doesn't know them.</summary>
    private async Task<string?> NameOfAsync(Guid guid)
    {
        var directoryPerson = await directory.GetPersonAsync(guid);
        return directoryPerson is null || directoryPerson.IsNotFound ? null : personsMapper.ToPersonDto(directoryPerson).DisplayName;
    }
}
