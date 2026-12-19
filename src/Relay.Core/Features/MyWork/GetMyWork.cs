using System.Net;
using System.Text.RegularExpressions;
using Relay.Core.Common.Messaging;
using Microsoft.Extensions.Caching.Memory;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Auditing;
using Relay.Core.Features.Persons.Mapping;

namespace Relay.Core.Features.MyWork;

/// <summary>My work for the caller, every block in <paramref name="Year"/>.</summary>
public record GetMyWorkQuery(int Year) : IRequest<MyWorkResponse>;

public sealed partial class GetMyWorkHandler(
    IUnitOfWork unitOfWork,
    IAssignmentVisibilityResolver visibility,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper,
    IMemoryCache cache)
    : IRequestHandler<GetMyWorkQuery, MyWorkResponse>
{
    /// <summary>Rows per task block; "Show all" opens the full list.</summary>
    public const int BlockSize = 10;

    public const int ActivitySize = 20;

    /// <summary>How far back "Activity" looks.</summary>
    public const int ActivityDays = 14;

    private const int CommentLength = 160;

    public async Task<MyWorkResponse> Handle(GetMyWorkQuery request, CancellationToken cancellationToken)
    {
        var context = await visibility.ForCallerAsync(cancellationToken);
        var me = context.Viewer.UserGuid;
        var year = request.Year;
        var repo = unitOfWork.AssignmentRepository;
        var since = DateTime.UtcNow.AddDays(-ActivityDays);

        // One DbContext: the reads go one after another.
        var inProgress = await repo.GetMyOpenWorkAsync(me, year, BlockSize, context, cancellationToken);
        var awaiting = await repo.GetAwaitingMyApprovalAsync(me, year, BlockSize, context, cancellationToken);
        var viewed = await repo.GetRecentlyViewedAsync(me, year, BlockSize, context, cancellationToken);
        var changed = await repo.GetRecentlyChangedByAsync(me, year, BlockSize, context, cancellationToken);
        var changes = await repo.GetActivityChangesAsync(me, year, since, ActivitySize, context, cancellationToken);
        var comments = await repo.GetActivityCommentsAsync(me, year, since, ActivitySize, context, cancellationToken);
        var pinned = await repo.GetPinnedTasksAsync(me, year, context, cancellationToken);

        var names = await DirectoryNames.ResolveAsync(
            changes.Select(c => c.ActorGuid).Concat(comments.Select(c => c.AuthorGuid)), directory, personsMapper, cache);

        var activity = changes
            .Select(c => new MyWorkActivityResponse
            {
                Task = ToResponse(c.Task),
                Actor = names[c.ActorGuid],
                AtUtc = c.OccurredAtUtc,
                Kinds = c.Kinds.Select(k => k.ToString()).ToList(),
            })
            .Concat(comments.Select(c => new MyWorkActivityResponse
            {
                Task = ToResponse(c.Task),
                Actor = names[c.AuthorGuid],
                AtUtc = c.CreatedAtUtc,
                Kinds = [],
                Comment = PlainStart(c.Text),
            }))
            .OrderByDescending(a => a.AtUtc)
            .Take(ActivitySize)
            .ToList();

        return new MyWorkResponse
        {
            InProgress = ToResponse(inProgress),
            AwaitingMe = ToResponse(awaiting),
            Viewed = viewed.Select(ToResponse).ToList(),
            ChangedByMe = changed.Select(ToResponse).ToList(),
            Activity = activity,
            Pinned = pinned.Select(ToResponse).ToList(),
        };
    }

    private static MyWorkBlockResponse ToResponse(MyWorkTaskPage page)
        => new() { Items = page.Items.Select(ToResponse).ToList(), Total = page.Total };

    private static MyWorkRecentResponse ToResponse(MyWorkRecent recent)
        => new() { Task = ToResponse(recent.Task), AtUtc = recent.AtUtc };

    private static MyWorkTaskResponse ToResponse(MyWorkTask t) => new()
    {
        Id = t.Id,
        Code = t.Code,
        Name = t.Name,
        State = (AssignmentState)t.State,
        DateOfExpectedCompletion = t.DateOfExpectedCompletion,
        PercentFinished = t.PercentFinished,
        CanceledByAncestor = t.CanceledByAncestor,
    };

    /// <summary>A comment's text without its markup, cut at a word near <see cref="CommentLength"/>.</summary>
    public static string PlainStart(string html)
    {
        var text = WhiteSpace().Replace(WebUtility.HtmlDecode(Tags().Replace(html, " ")), " ").Trim();
        if (text.Length <= CommentLength)
            return text;

        var cut = text.LastIndexOf(' ', CommentLength);
        return text[..(cut > CommentLength / 2 ? cut : CommentLength)].TrimEnd(' ', ',', '.', ';', ':') + "…";
    }

    [GeneratedRegex("<[^>]*>")]
    private static partial Regex Tags();

    [GeneratedRegex(@"\s+")]
    private static partial Regex WhiteSpace();
}
