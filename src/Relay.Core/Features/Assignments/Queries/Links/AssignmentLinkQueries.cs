using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Contracts.Links;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Models;

namespace Relay.Core.Features.Assignments.Queries.Links;

// "Related to".

/// <summary>The task's links, newest first; a linked task the caller may not open is a stub.</summary>
public record GetAssignmentLinksQuery(int Id) : IRequest<List<AssignmentLinkResponse>>;

/// <summary>Tasks the picker offers for linking to <paramref name="Id"/>, by name or number.</summary>
public record SearchLinkCandidatesQuery(int Id, string Term) : IRequest<List<LinkedAssignmentResponse>>;

public sealed class AssignmentLinkQueryHandler(IUnitOfWork unitOfWork, IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetAssignmentLinksQuery, List<AssignmentLinkResponse>>,
      IRequestHandler<SearchLinkCandidatesQuery, List<LinkedAssignmentResponse>>
{
    /// <summary>Enough to pick from; a longer list means the words should be more exact.</summary>
    public const int CandidateCount = 20;

    public async Task<List<AssignmentLinkResponse>> Handle(GetAssignmentLinksQuery request, CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);

        // Any department and year: what the caller may open anywhere, as on the detail page itself.
        var context = await visibility.ForCallerAsync(cancellationToken);
        var links = await unitOfWork.AssignmentRepository.GetLinksAsync(request.Id, context, cancellationToken);

        return links.Select(l => new AssignmentLinkResponse
        {
            Id = l.LinkId,
            Target = l.Visible
                ? new LinkedAssignmentResponse
                {
                    Id = l.OtherId,
                    Code = l.Code!,
                    Name = l.Name!,
                    State = (AssignmentState)l.State!.Value,
                    DateOfExpectedCompletion = l.DateOfExpectedCompletion!.Value,
                    Year = l.Year!.Value,
                    DepartmentAbbreviation = l.DepartmentAbbreviation ?? string.Empty,
                    CanceledByAncestor = l.CanceledByAncestor,
                }
                : null,
        }).ToList();
    }

    public async Task<List<LinkedAssignmentResponse>> Handle(SearchLinkCandidatesQuery request, CancellationToken cancellationToken)
    {
        await visibility.EnsureVisibleAsync(request.Id, cancellationToken);
        if (string.IsNullOrWhiteSpace(request.Term))
            return [];

        var context = await visibility.ForCallerAsync(cancellationToken);
        var found = await unitOfWork.AssignmentRepository.SearchLinkCandidatesAsync(
            request.Id, request.Term, CandidateCount, context, cancellationToken);

        return found.Select(c => new LinkedAssignmentResponse
        {
            Id = c.Id,
            Code = c.Code,
            Name = c.Name,
            State = (AssignmentState)c.State,
            DateOfExpectedCompletion = c.DateOfExpectedCompletion,
            Year = c.Year,
            DepartmentAbbreviation = c.DepartmentAbbreviation,
            CanceledByAncestor = c.CanceledByAncestor,
        }).ToList();
    }
}
