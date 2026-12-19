using Relay.Core.Features.Assignments.Queries.Links;
using Relay.Core.Common.Messaging;
using Relay.Core.Contracts.People;
using Relay.Core.Contracts.Persistence;
using Relay.Core.Domain.Entities;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Persons.Models;
using Relay.Core.Common;
using Relay.Core.Features.Assignments.Contracts.Queries.GetHierarchy;

namespace Relay.Core.Features.Assignments.Queries.GetAssignmentHierarchyChildren;

public class GetAssignmentHierarchyChildrenHandler(
    IUnitOfWork unitOfWork,
    IPeopleDirectory directory,
    IAssignmentVisibilityResolver visibility)
    : IRequestHandler<GetAssignmentHierarchyChildrenQuery, List<GetAssignmentHierarchyResponse>>
{
    public async Task<List<GetAssignmentHierarchyResponse>> Handle(
        GetAssignmentHierarchyChildrenQuery request,
        CancellationToken cancellationToken)
    {
        var context = await visibility.ForAssignmentAsync(request.Id, cancellationToken);
        var db = await unitOfWork.AssignmentRepository.GetHierarchyChildrenAsync(request.Id, context);
        if (db.Count == 0)
            return [];

        List<GetAssignmentHierarchyResponse> nodes = [.. await Task.WhenAll(db.Select(x => MapAssignmentToHierarchyResponse(x, request.UserGuid)))];
        await unitOfWork.AssignmentRepository.FillLinkCountsAsync(nodes, r => r.Id, (r, n) => r.LinkCount = n, cancellationToken);
        return nodes;
    }

    private async Task<GetAssignmentHierarchyResponse> MapAssignmentToHierarchyResponse(AssignmentHierarchyNode db, string userGuid)
    {
        var userId = new Guid(userGuid);
        var solvers = await MapPeopleBo(db.AssignmentPeople, Relationship.Solver);
        var canEditData = SubTaskCreationPolicy.Evaluate(db, userId);

        return new GetAssignmentHierarchyResponse
        {
            SolverList = solvers.ConvertAll(s => new GetAssignmentHierarchyPersonResponse { GUID = s.Guid, DisplayName = s.DisplayName }),
            Id = db.Id,
            RootId = db.RootId,
            Code = db.Code,
            HasChildren = db.HasChildren,
            Level = db.Level,
            Name = db.Name,
            ParentId = db.ParentId,
            PercentFinished = db.PercentFinished,
            DateStarted = db.DateStarted,
            DateOfExpectedCompletion = db.DateOfExpectedCompletion,
            State = (GetAssignmentHierarchyStateResponse)db.State,
            CanEdit = canEditData.Item1,
            CanEditTooltip = canEditData.Item2
        };
    }

    private async Task<List<PersonDto>> MapPeopleBo(IEnumerable<AssignmentPerson> source, Relationship relationship)
    {
        var filtered = source.Where(x => x.Relationship == relationship);
        var directoryPeople = await Task.WhenAll(filtered.ToList().ConvertAll(x => directory.GetPersonAsync(x.PersonGuid)));
        return directoryPeople.Select(ToPersonDto).ToList();
    }

    private static PersonDto ToPersonDto(DirectoryPerson u) => new()
    {
        DisplayName = u.DisplayName,
        Guid = u.Guid,
        Username = u.Username,
        Email = u.Email
    };
}
