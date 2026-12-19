using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Extensions;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Persons.Mapping;
using Relay.Core.Features.Refs;

namespace Relay.Core.Common.Security;

/// <summary>
/// Rewrites the references in rich text on save: the text of each
/// <c>span[data-ref]</c> is what the server says, never what the client sent, and the author can't plant a
/// reference to a task they can't open. Runs right after <see cref="RichHtmlPolicy.Sanitize"/>.
/// </summary>
public interface IRichRefNormalizer
{
    /// <param name="sanitizedHtml">Already passed <see cref="RichHtmlPolicy.Sanitize"/>.</param>
    /// <param name="assignmentId">The task the text belongs to; null on create.</param>
    Task<string> NormalizeAsync(string sanitizedHtml, int? assignmentId, CancellationToken ct);
}

public sealed class RichRefNormalizer(
    IUnitOfWork unitOfWork,
    IAssignmentVisibilityResolver visibility,
    IRefScope scope,
    ICurrentUserPrincipal currentUser,
    IPeopleDirectory directory,
    IPersonsMapper personsMapper) : IRichRefNormalizer
{
    /// <summary>More than this in one text keep their text but stop being references.</summary>
    public const int MaxRefs = 50;

    public async Task<string> NormalizeAsync(string sanitizedHtml, int? assignmentId, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(sanitizedHtml) || !sanitizedHtml.Contains("data-ref", StringComparison.Ordinal))
            return sanitizedHtml;

        var body = RichRefs.Parse(sanitizedHtml);
        var spans = body.QuerySelectorAll("span[data-ref]").ToList();
        foreach (var extra in spans.Skip(MaxRefs))
        {
            extra.RemoveAttribute("data-ref");
            extra.RemoveAttribute("data-id");
        }
        spans = spans.Take(MaxRefs).ToList();

        await AssignmentsAsync(spans.Where(s => s.GetAttribute("data-ref") == "assignment").ToList(), assignmentId, ct);
        await PeopleAsync(spans.Where(s => s.GetAttribute("data-ref") == "person").ToList());

        return body.InnerHtml;
    }

    /// <summary>
    /// A task the author may open and reference reads its current number; any
    /// other, and the task the text belongs to, becomes plain "#?".
    /// </summary>
    private async Task AssignmentsAsync(List<IElement> spans, int? self, CancellationToken ct)
    {
        if (spans.Count == 0)
            return;

        var ids = spans.Select(s => int.Parse(s.GetAttribute("data-id")!)).Where(id => id != self).Distinct().ToList();
        var codes = new Dictionary<int, string>();
        if (ids.Count > 0)
        {
            var departments = await scope.ReferenceableDepartmentIdsAsync(null, ct);
            var context = await visibility.ForCallerAsync(ct);
            codes = (await unitOfWork.AssignmentRepository.GetAssignmentRefsAsync(ids, context, ct, departments))
                .ToDictionary(r => r.Id, r => r.Code);
        }

        foreach (var span in spans)
        {
            if (codes.TryGetValue(int.Parse(span.GetAttribute("data-id")!), out var code))
                span.TextContent = "#" + code.SeparateCodeForView();
            else
                span.Replace(span.Owner!.CreateTextNode("#?"));
        }
    }

    /// <summary>
    /// A known person reads their current name; an unknown one, and the author, is
    /// left as plain text.
    /// </summary>
    private async Task PeopleAsync(List<IElement> spans)
    {
        if (spans.Count == 0)
            return;

        currentUser.Principal.TryGetGuid(out var author);
        foreach (var own in spans.Where(s => Guid.Parse(s.GetAttribute("data-id")!) == author && author != Guid.Empty).ToList())
        {
            own.Replace(own.Owner!.CreateTextNode(own.TextContent));
            spans.Remove(own);
        }
        if (spans.Count == 0)
            return;

        var guids = spans.Select(s => Guid.Parse(s.GetAttribute("data-id")!)).Distinct().ToList();
        Dictionary<Guid, string> names;
        try
        {
            names = (await directory.GetPeopleAsync(guids))
                .Where(u => !u.IsNotFound && Guid.TryParse(u.Guid, out _))
                .Select(personsMapper.ToPersonDto)
                .GroupBy(p => Guid.Parse(p.Guid))
                .ToDictionary(g => g.Key, g => g.First().DisplayName);
        }
        catch (Exception)
        {
            // The directory is down: keep the mentions as the client sent them rather than lose them.
            return;
        }

        foreach (var span in spans)
        {
            var guid = Guid.Parse(span.GetAttribute("data-id")!);
            if (names.TryGetValue(guid, out var name))
            {
                span.SetAttribute("data-id", guid.ToString());
                span.TextContent = "@" + name;
            }
            else
                span.Replace(span.Owner!.CreateTextNode(span.TextContent));
        }
    }
}

/// <summary>Reads references out of stored rich text.</summary>
public static class RichRefs
{
    internal static IElement Parse(string html)
        => new HtmlParser().ParseDocument("<!DOCTYPE html><html><body>" + html + "</body></html>").Body!;

    /// <summary>The people mentioned in <paramref name="html"/>: distinct, in order of appearance.</summary>
    public static IReadOnlyList<Guid> PersonGuids(string? html)
    {
        if (string.IsNullOrEmpty(html) || !html.Contains("data-ref", StringComparison.Ordinal))
            return [];

        return Parse(html).QuerySelectorAll("span[data-ref=\"person\"]")
            .Select(s => Guid.TryParse(s.GetAttribute("data-id"), out var g) ? g : Guid.Empty)
            .Where(g => g != Guid.Empty)
            .Distinct()
            .ToList();
    }
}
