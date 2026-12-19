using Relay.Core.Common.Messaging;
using Relay.Core.Common.Behaviors;
using Relay.Core.Common.Security;
using Relay.Core.Contracts.Persistence.Repositories;
using Relay.Core.Domain.Enums;
using Relay.Core.Features.Assignments.Authorization;
using Relay.Core.Features.Assignments.Commands.InlineEdit;
using Relay.Core.Features.Assignments.Models;
using Relay.Core.Features.Assignments.Validation;

namespace Relay.Core.Features.Teams;

// A team added to Coworker or Informed: its members as they are
// now, as individuals, in one save. The task does not remember the team; a later change to it
// changes no task.

public sealed record AddTeamToAssignmentRequest(int TeamId, Relationship Role);

/// <summary>The task as it now is, and who was left out because they already hold another role.</summary>
public sealed record AddTeamToAssignmentResponse(byte[] RowVersion, AssignmentDetail Detail, int Added, List<string> Skipped);

public sealed record AddedTeam(byte[] RowVersion, int Added, List<string> Skipped);

public record AddTeamToAssignmentCommand(int Id, int TeamId, Relationship Role) : IRequest<AddedTeam>;

/// <summary>Whoever may edit the task, with a team they may see.</summary>
public sealed class AddTeamToAssignmentAuthorizer(
    ICurrentUserPrincipal currentUser,
    IAssignmentAuthorizationService authorizationService,
    ITeamAccess access) : IAuthorizer<AddTeamToAssignmentCommand>
{
    public async Task<AuthorizationResult> AuthorizeAsync(AddTeamToAssignmentCommand request, CancellationToken cancellationToken)
    {
        var write = await AssignmentWriteGuard.AuthorizeAsync(currentUser, authorizationService, request.Id, "edit this assignment");
        if (write.IsAuthorized)
            await access.GetReadableAsync(request.TeamId, cancellationToken);
        return write;
    }
}

public sealed class AddTeamToAssignmentHandler(InlineEditSession session, ITeamRepository teams)
    : IRequestHandler<AddTeamToAssignmentCommand, AddedTeam>
{
    public async Task<AddedTeam> Handle(AddTeamToAssignmentCommand request, CancellationToken cancellationToken)
    {
        if (request.Role is not (Relationship.Coworker or Relationship.Informed))
            throw InlineEditSession.Refuse("role", AssignmentRules.SolverIsSet);

        var members = await teams.GetMemberGuidsAsync(request.TeamId, cancellationToken);
        var added = 0;
        var skipped = new List<string>();

        var rowVersion = await session.RunAsync(request.Id, async a =>
        {
            foreach (var person in members)
            {
                var role = a.AssignmentPeople.FirstOrDefault(p => p.PersonGuid == person)?.Relationship;
                if (role == request.Role)
                    continue;
                var name = await session.NameOfAsync(person);
                if (role is not null)
                {
                    // Each person holds one role: whoever is already Solver or in the other list stays there.
                    skipped.Add(name ?? $"Unknown user ({person.ToString()[..8]})");
                    continue;
                }
                a.AssignPerson(person, request.Role, name);
                added++;
            }
        }, cancellationToken, people: members);

        return new AddedTeam(rowVersion, added, skipped);
    }
}
